#nullable enable
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace XtermSharp.Net.Avalonia.Bridge;

/// <summary>
/// Adapter between host byte I/O and the non-thread-safe <see cref="Terminal"/> engine.
/// Owns the terminal lock and the dirty-flag contract: transport reads (background
/// thread) feed under the lock; the UI renders under the same lock via
/// <see cref="AcquireLock"/>. No I/O is awaited while holding the lock.
/// </summary>
/// <remarks>
/// <para>
/// The bridge depends only on <see cref="ITerminalTransport"/> / <see cref="ITerminalOutputSink"/>,
/// so hosts plug in an SSH channel, a PTY or a replay driver without the control
/// layer referencing any transport library (dependency inversion at the seam).
/// </para>
/// <para>
/// Threading contract: <see cref="StateChanged"/> and the clipboard events are
/// raised on whichever thread the transport reads on. Consumers must only set a
/// flag or post to the UI thread; clipboard APIs in particular are UI-thread-only.
/// </para>
/// </remarks>
public sealed class TerminalBridge : ITerminalDelegate, ITerminalOutputSink, IDisposable
{
    /// <summary>
    /// object (not System.Threading.Lock) because the package also targets net8.0.
    /// </summary>
    private readonly object _terminalLock = new();
    private readonly Terminal _terminal;
    private readonly SearchService _search;
    private ITerminalTransport? _transport;
    private Action<ReadOnlyMemory<byte>>? _dataHandler;
    private Action? _disconnectHandler;
    /// <summary>
    /// start dirty: first frame must paint
    /// </summary>
    private int _dirtyFlag = 1;
    /// <summary>
    /// buffer changed since last search → snapshot/highlights unusable
    /// </summary>
    private bool _searchStale;
    private bool _disposed;

    /// <summary>
    /// Raised when the remote program set the window title (OSC 0/2).
    /// Raised on the transport/parser thread.
    /// </summary>
    public event Action<string>? TitleChanged;

    /// <summary>Raised when the remote program rang the bell (BEL, 0x07).</summary>
    public event Action? BellRang;

    /// <summary>
    /// OSC 52 clipboard write passed the security gate — the host should put the
    /// decoded text on the system clipboard. Raised on the transport/parser
    /// thread: consumers MUST post to the UI thread (clipboard APIs are
    /// UI-thread-only).
    /// </summary>
    public event Action<string>? ClipboardWriteRequested;

    /// <summary>
    /// OSC 52 clipboard query passed the gate — the host should read the
    /// clipboard and answer via <see cref="SendClipboardQueryResponse"/>.
    /// Raised on the transport/parser thread; same UI-thread rule.
    /// </summary>
    public event Action<string>? ClipboardQueryRequested;

    /// <summary>
    /// Raised on the transport thread when terminal state changes (data fed,
    /// scroll, cursor style). Consumers must only set a flag or post to the UI thread.
    /// </summary>
    public event Action? StateChanged;

    /// <summary>The engine. All access must hold <see cref="AcquireLock"/>.</summary>
    public Terminal Terminal => _terminal;

    /// <summary>
    /// Creates an unattached bridge with 80x24 / 5000 scrollback / xterm-256color
    /// defaults; call <see cref="Attach"/> once the transport exists.
    /// </summary>
    public TerminalBridge()
        : this((TerminalOptions?)null)
    {
    }

    /// <summary>
    /// Creates an unattached bridge with explicit engine options.
    /// </summary>
    /// <param name="options">Grid size, scrollback and feature gates; null selects the defaults.</param>
    public TerminalBridge(TerminalOptions? options)
    {
        _terminal = new Terminal(this, options ?? new TerminalOptions
        {
            Cols = 80,
            Rows = 24,
            Scrollback = 5000,
            ConvertEol = false,
            TermName = "xterm-256color"
        });

        _terminal.BellEvent += _ => BellRang?.Invoke();
        _terminal.Scrolled += (_, _) => MarkDirty();
        _terminal.CursorStyleChanged += (_, _) => MarkDirty();
        // Engine (parser thread) raises; the host must post to the UI thread
        // before touching the system clipboard.
        _terminal.ClipboardWrite += (_, text) => ClipboardWriteRequested?.Invoke(text);
        _terminal.ClipboardQuery += (_, selection) => ClipboardQueryRequested?.Invoke(selection);
        _search = new SearchService(_terminal);
    }

    /// <summary>
    /// Creates a bridge already attached to <paramref name="transport"/>, with the
    /// default engine options.
    /// </summary>
    /// <param name="transport">Byte pipe carrying remote output and local input.</param>
    public TerminalBridge(ITerminalTransport transport)
        : this()
    {
        Attach(transport);
    }

    /// <summary>
    /// Enters the terminal lock (guard object for <c>lock</c> statements). The
    /// renderer draws inside this scope; never await I/O inside it.
    /// </summary>
    /// <returns>Guard object shared by every engine/selection/buffer access.</returns>
    public object AcquireLock() => _terminalLock;

    /// <summary>
    /// Atomically consumes the dirty flag (Interlocked.Exchange): true means
    /// "state changed since last paint" — the frame timer's repaint condition.
    /// </summary>
    /// <returns><c>true</c> when a repaint is required.</returns>
    public bool ConsumeDirty() => Interlocked.Exchange(ref _dirtyFlag, 0) == 1;

    /// <summary>Flags the next frame for repaint (thread-safe).</summary>
    public void MarkDirty()
    {
        Interlocked.Exchange(ref _dirtyFlag, 1);
        StateChanged?.Invoke();
    }

    /// <summary>
    /// Subscribes the bridge to a transport exactly once per bridge lifetime
    /// (one bridge per connection/tab).
    /// </summary>
    /// <param name="transport">Byte pipe carrying remote output and local input.</param>
    /// <exception cref="InvalidOperationException">A transport is already attached.</exception>
    public void Attach(ITerminalTransport transport)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(transport);

        if (_transport is not null)
        {
            throw new InvalidOperationException("Bridge is already attached to a transport.");
        }

        _transport = transport;
        _dataHandler = OnTransportDataReceived;
        _disconnectHandler = OnTransportDisconnected;
        transport.DataReceived += _dataHandler;
        transport.Disconnected += _disconnectHandler;
    }

    /// <summary>
    /// Inbound path: memory is valid only for the callback duration (transport
    /// contract) — copy into a rented array, feed under the lock, return the rental.
    /// The engine's UTF-8 decoder carries split sequences across packets.
    /// </summary>
    /// <param name="data">Remote output chunk.</param>
    private void OnTransportDataReceived(ReadOnlyMemory<byte> data)
    {
        var rented = ArrayPool<byte>.Shared.Rent(data.Length);
        try
        {
            data.CopyTo(rented);
        }
        catch (ArgumentException)
        {
            // Defensive: a transport that reuses its buffer concurrently is broken;
            // drop the chunk rather than corrupt the parse stream (Invariant).
            ArrayPool<byte>.Shared.Return(rented);
            return;
        }

        // Feed in bounded slices, releasing the lock between them: a 16 KB packet
        // can take tens of ms to parse, and holding the lock for the whole packet
        // starves the ~60 FPS renderer (visible stalls during `yes` floods). The
        // parser keeps its state machine across Feed calls, so slicing mid-escape
        // sequence is safe, and the reading buffer handles split UTF-8 sequences.
        const int sliceSize = 512;
        var offset = 0;
        var sliceSw = Stopwatch.StartNew();
        while (offset < data.Length)
        {
            var slice = Math.Min(sliceSize, data.Length - offset);
            lock (_terminalLock)
            {
                // Feed(byte[], len) parses from index 0, so slice via the
                // pointer overload instead of copying per slice.
                unsafe
                {
                    fixed (byte* p = &rented[offset])
                    {
                        _terminal.Feed((nint)p, slice);
                    }
                }
            }

            offset += slice;
            // Budget ~4 ms of parsing per 16 ms frame, then yield so a waiting
            // renderer acquires the lock instead of the reader re-entering it
            // back-to-back (Windows locks are not fair queues).
            if (sliceSw.ElapsedMilliseconds >= 4 && offset < data.Length)
            {
                Thread.Sleep(1);
                sliceSw.Restart();
            }
        }

        ArrayPool<byte>.Shared.Return(rented);
        _searchStale = true; // buffer content changed: search snapshot may no longer map to lines
        MarkDirty();
    }

    /// <summary>
    /// Transport closed: surface a visible notice in the terminal itself
    /// (PuTTY-style) so the user sees why the session ended.
    /// </summary>
    private void OnTransportDisconnected()
    {
        lock (_terminalLock)
        {
            _terminal.Feed(Encoding.UTF8.GetBytes("\r\n\x1b[90m[connection closed]\x1b[0m\r\n"));
        }

        MarkDirty();
    }

    /// <summary>
    /// Sends user input (typed keys, pasted text, encoded mouse events) to the
    /// transport. The span is only valid for the call, so implementations that
    /// queue it must copy.
    /// </summary>
    /// <param name="utf8OrVtBytes">UTF-8/VT bytes.</param>
    public void SendUserInput(ReadOnlySpan<byte> utf8OrVtBytes)
    {
        if (_transport is not { } transport || utf8OrVtBytes.IsEmpty)
        {
            return;
        }

        try
        {
            transport.Send(utf8OrVtBytes);
        }
        catch (Exception)
        {
            // Best-effort input echo: a send failure means the transport is gone
            // (or going); the transport's Disconnected event is the user-facing
            // signal. Broad catch because the control must never crash the UI on
            // a host adapter failure (the library cannot know its exception types).
        }
    }

    /// <summary>
    /// <see cref="ITerminalOutputSink"/> implementation: bytes the engine produces
    /// for the remote side (DSR/DA replies, mouse reports, answerback) go straight
    /// to the transport via <see cref="SendUserInput"/>.
    /// </summary>
    /// <param name="data">UTF-8/VT payload; valid only for the call.</param>
    public void Write(ReadOnlySpan<byte> data) => SendUserInput(data);

    /// <summary>
    /// Drops scrollback history above the current viewport, keeping the visible
    /// screen and cursor intact (context-menu "Clear Scrollback").
    /// </summary>
    /// <remarks>
    /// The engine has no public API for this — <see cref="ITerminalBuffer"/> is
    /// read-only — so the internal circular list is trimmed in place under the
    /// terminal lock (the control assembly has an explicit InternalsVisibleTo grant).
    /// </remarks>
    public void ClearScrollback()
    {
        lock (_terminalLock)
        {
            // Internal Buffer (ITerminalBuffer is read-only by design); the
            // control assembly holds the explicit InternalsVisibleTo grant.
            var buffer = (Buffer)_terminal.Buffer;
            var history = buffer.Lines.Length - _terminal.Rows;
            if (history <= 0)
            {
                return; // no scrollback rows exist yet (also true for the alt buffer)
            }

            // TrimStart shifts the list origin; viewport rows keep their content.
            // Both anchors lose exactly the trimmed count (YBase counts history,
            // YDisp tracks it while scrolled back).
            buffer.Lines.TrimStart(history);
            buffer.YBase = Math.Max(0, buffer.YBase - history);
            buffer.YDisp = Math.Max(0, buffer.YDisp - history);
            _searchStale = true; // line indices shifted: search snapshot invalid
        }

        MarkDirty();
    }

    // ---- search (scrollback + screen) ----

    /// <summary>
    /// Searches scrollback and the visible screen for <paramref name="text"/>
    /// (case-insensitive, ordinal). Rebuilds the snapshot when the buffer changed
    /// since the last search (stale-flag design: never re-snapshot per network
    /// packet — that would starve the renderer).
    /// </summary>
    /// <param name="text">Search term; null/empty clears the result set.</param>
    /// <returns>Number of matches.</returns>
    public int SearchText(string text)
    {
        lock (_terminalLock)
        {
            if (_searchStale)
            {
                _search.Invalidate();
                _searchStale = false;
            }

            var count = _search.GetSnapshot().FindText(text);
            MarkDirty();
            return count;
        }
    }

    /// <summary>
    /// Advances to the next match (wrap-around), scrolls it into view and returns
    /// its 1-based index plus total; null when there are no matches.
    /// </summary>
    /// <returns>Match position, or null.</returns>
    public SearchMatchInfo? FindNext() => StepSearch(forward: true);

    /// <summary>Previous match (wrap-around); see <see cref="FindNext"/>.</summary>
    /// <returns>Match position, or null.</returns>
    public SearchMatchInfo? FindPrevious() => StepSearch(forward: false);

    /// <summary>Shared next/prev implementation; acquires the terminal lock itself.</summary>
    /// <param name="forward">Direction of the step.</param>
    /// <returns>Match position, or null when nothing matched.</returns>
    private SearchMatchInfo? StepSearch(bool forward)
    {
        lock (_terminalLock)
        {
            // Stale snapshot (output arrived since the search): rebuild it with
            // the same term BEFORE stepping, preserving the current position so
            // live output doesn't reset the user's place in the result list.
            if (_searchStale)
            {
                var old = _search.GetSnapshot();
                var term = old.LastSearch;
                var oldIndex = old.CurrentSearchResult;
                _search.Invalidate();
                _searchStale = false;
                if (!string.IsNullOrEmpty(term))
                {
                    var fresh = _search.GetSnapshot();
                    fresh.FindText(term);
                    fresh.CurrentSearchResult = Math.Min(oldIndex, fresh.LastSearchResults.Length - 1);
                }
            }

            var snapshot = _search.GetSnapshot();
            var result = forward ? snapshot.FindNext() : snapshot.FindPrevious();
            if (result is null)
            {
                return null;
            }

            ScrollMatchIntoView(result.Start.Y);
            MarkDirty();
            return new SearchMatchInfo(snapshot.CurrentSearchResult + 1, snapshot.LastSearchResults.Length);
        }
    }

    /// <summary>
    /// Centers the match row in the viewport via the user-scroll path (negative
    /// deltas set the engine's user-scrolling flag, keeping the view pinned while
    /// output continues — the live cursor must not yank the user's place).
    /// </summary>
    /// <param name="bufferRow">Match row in buffer coordinates.</param>
    private void ScrollMatchIntoView(int bufferRow)
    {
        var buffer = _terminal.Buffer;
        var viewRow = bufferRow - buffer.ViewportY;
        if (viewRow >= 0 && viewRow < _terminal.Rows)
        {
            return; // already visible: no viewport move
        }

        var target = Math.Clamp(bufferRow - _terminal.Rows / 2, 0, buffer.ScrollbackCount);
        _terminal.ScrollLines(target - buffer.ViewportY);
    }

    /// <summary>
    /// Marks the search snapshot stale after direct engine manipulation (host
    /// replay tools, tests). The transport feed path sets this internally.
    /// </summary>
    public void MarkBufferChanged() => _searchStale = true;

    /// <summary>Clears search state and highlights (search bar closed / term emptied).</summary>
    public void ClearSearch()
    {
        lock (_terminalLock)
        {
            _search.Invalidate();
            _searchStale = false;
        }

        MarkDirty();
    }

    /// <summary>
    /// Answers an OSC 52 clipboard query with the clipboard text (null/empty →
    /// empty payload). Base64-encodes UTF-8 and routes the response to the remote
    /// through the engine's send path. Call from the UI thread AFTER clipboard I/O
    /// completes — never under the terminal lock (no engine state is read).
    /// </summary>
    /// <param name="selection">Selection target from the query (echoed back).</param>
    /// <param name="text">Clipboard text, or null when empty/unavailable.</param>
    public void SendClipboardQueryResponse(string selection, string? text)
    {
        if (_disposed)
        {
            return; // late clipboard completion after tab close: drop the answer
        }

        var payload = string.IsNullOrEmpty(text) ? "" : Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        // SendResponse → delegate.Send → SendUserInput: fire-and-forget network
        // path, safe outside the lock (no engine buffer access).
        _terminal.SendResponse($"\x1b]52;{selection};{payload}\x1b\\");
    }

    /// <summary>
    /// Snapshot of current matches for the renderer: one entry per match, each a
    /// list of per-row (row, startCol, endColExclusive) segments in buffer
    /// coordinates (wrapped matches span rows). Caller MUST hold
    /// <see cref="AcquireLock"/>. Returns empty when the buffer changed since the
    /// search (stale highlights are hidden, not mis-drawn).
    /// </summary>
    /// <returns>Per-match row segments.</returns>
    public IReadOnlyList<IReadOnlyList<(int Row, int StartCol, int EndCol)>> GetSearchHighlights()
    {
        if (_searchStale)
        {
            return [];
        }

        var snapshot = _search.GetSnapshot();
        var results = snapshot.LastSearchResults;
        if (results is null || results.Length == 0)
        {
            return [];
        }

        var matches = new List<IReadOnlyList<(int, int, int)>>(results.Length);
        var cols = _terminal.Cols;
        foreach (var r in results)
        {
            var segments = new List<(int, int, int)>();
            // SearchResult.End is exclusive-ish (index + len); clamp defensively.
            var startRow = Math.Min(r.Start.Y, r.End.Y);
            var endRow = Math.Max(r.Start.Y, r.End.Y);
            for (var row = startRow; row <= endRow; row++)
            {
                var startCol = row == r.Start.Y ? Math.Clamp(r.Start.X, 0, cols) : 0;
                var endCol = row == r.End.Y ? Math.Clamp(r.End.X, 0, cols) : cols;
                if (endCol > startCol)
                {
                    segments.Add((row, startCol, endCol));
                }
            }

            matches.Add(segments);
        }

        return matches;
    }

    /// <summary>
    /// 1-based index of the currently selected match and total count, or null when
    /// no active search results. Caller MUST hold <see cref="AcquireLock"/>.
    /// </summary>
    public SearchMatchInfo? CurrentSearchMatch
    {
        get
        {
            if (_searchStale)
            {
                return null;
            }

            var snapshot = _search.GetSnapshot();
            if (snapshot.LastSearchResults is not { Length: > 0 } results || snapshot.CurrentSearchResult < 0)
            {
                return null;
            }

            return new SearchMatchInfo(snapshot.CurrentSearchResult + 1, results.Length);
        }
    }

    /// <summary>
    /// Applies a viewport change to the engine grid and notifies the remote side
    /// (SIGWINCH). No-op when the grid size is unchanged.
    /// </summary>
    /// <param name="columns">Column count derived from the control's pixel width.</param>
    /// <param name="rows">Row count derived from the control's pixel height.</param>
    /// <param name="widthPixels">Control width in pixels.</param>
    /// <param name="heightPixels">Control height in pixels.</param>
    public void NotifyViewportResized(int columns, int rows, int widthPixels, int heightPixels)
    {
        var cols = Math.Max(2, columns);
        var rowCount = Math.Max(1, rows);
        lock (_terminalLock)
        {
            if (_terminal.Cols == cols && _terminal.Rows == rowCount)
            {
                return; // no grid change: skip both engine resize and window-change
            }

            _terminal.Resize(cols, rowCount);
            _searchStale = true; // reflow changed line indices
        }

        // Outside the lock: network-adjacent call (threading rule).
        try
        {
            _transport?.Resize(cols, rowCount, widthPixels, heightPixels);
        }
        catch (Exception)
        {
            // A dead transport raises Disconnected, which is the user-facing
            // signal; a resize race during teardown must not propagate into layout.
        }

        MarkDirty();
    }

    // ---- ITerminalDelegate: engine → remote responses (DSR/DA/mouse) ----

    /// <summary>Engine-generated response bytes go straight to the transport.</summary>
    /// <param name="data">Payload; valid only for the call.</param>
    void ITerminalDelegate.Send(byte[] data) => SendUserInput(data);

    /// <summary>OSC title change → UI event.</summary>
    /// <param name="source">Terminal that raised the callback.</param>
    /// <param name="title">New window title.</param>
    void ITerminalDelegate.SetTerminalTitle(Terminal source, string title) => TitleChanged?.Invoke(title);

    /// <summary>Icon title: not surfaced by the control.</summary>
    /// <param name="source">Terminal that raised the callback.</param>
    /// <param name="title">New icon title.</param>
    void ITerminalDelegate.SetTerminalIconTitle(Terminal source, string title) { }

    /// <summary>Cursor re-shown: repaint.</summary>
    /// <param name="source">Terminal that raised the callback.</param>
    void ITerminalDelegate.ShowCursor(Terminal source) => MarkDirty();

    /// <summary>
    /// Remote-requested resize (CSI 8;rows;cols t): ignored — the local window
    /// size is authoritative in this control (xterm/PuTTY default behavior).
    /// </summary>
    /// <param name="source">Terminal that raised the callback.</param>
    void ITerminalDelegate.SizeChanged(Terminal source) { }

    /// <summary>Window manipulation queries: null lets the engine pick defaults.</summary>
    /// <param name="source">Terminal that raised the callback.</param>
    /// <param name="command">Report being requested.</param>
    /// <param name="args">Parameters sent by the remote program.</param>
    /// <returns>Always null (engine default answer).</returns>
    string ITerminalDelegate.WindowCommand(Terminal source, WindowManipulationCommand command, int[] args) => null!;

    /// <summary>
    /// Buffer read-back (DECRQCRA checksums) allowed: needed for vttest/esctest
    /// conformance runs against a test rig. Hosts that embed untrusted programs
    /// should subclass-free override this by composing their own delegate.
    /// </summary>
    /// <returns>Always <c>true</c>.</returns>
    bool ITerminalDelegate.IsProcessTrusted() => true;

    /// <summary>
    /// Detaches from the transport so late callbacks cannot reach a dead bridge.
    /// The engine and its lock stay usable (the control may still read them).
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_transport is { } transport)
        {
            transport.DataReceived -= _dataHandler;
            transport.Disconnected -= _disconnectHandler;
            _transport = null;
        }
    }
}
