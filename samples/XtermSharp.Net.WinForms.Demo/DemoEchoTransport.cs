using System;
using System.Collections.Concurrent;
using System.Text;
using System.Threading;
using XtermSharp.Net;

namespace XtermSharp.Net.WinForms.Demo;

/// <summary>
/// In-process byte pipe for the sample: it prints a banner and echoes whatever the
/// control sends back. No SSH, no PTY - it only demonstrates the
/// <see cref="ITerminalTransport"/> seam.
/// </summary>
/// <remarks>
/// Producer/consumer: <see cref="Send"/> (UI thread) enqueues, a background thread
/// raises <see cref="DataReceived"/>. The contract forbids calling back into the
/// terminal from inside <see cref="Send"/>.
/// </remarks>
public sealed class DemoEchoTransport : ITerminalTransport, IDisposable
{
    private readonly BlockingCollection<byte[]> _outbound = new();
    private readonly Thread _reader;

    /// <summary>Raised on the background thread for every echoed chunk.</summary>
    public event Action<ReadOnlyMemory<byte>>? DataReceived;

    /// <summary>Raised when the demo ends (never during normal use).</summary>
    public event Action? Disconnected;

    /// <summary>Starts the consumer thread.</summary>
    public DemoEchoTransport()
    {
        _reader = new Thread(Pump) { IsBackground = true, Name = "demo-echo" };
        _reader.Start();
    }

    /// <summary>Emits the welcome banner once the control is attached.</summary>
    public void Start() => Post(
        "\x1b[1;32mXtermSharp.Net.WinForms\x1b[0m demo - in-process echo transport.\r\n" +
        "Type anything: keystrokes and escape sequences are echoed back.\r\n\r\n");

    /// <summary>Stops the consumer thread and closes the pipe.</summary>
    public void Stop()
    {
        _outbound.CompleteAdding();
        Disconnected?.Invoke();
    }

    /// <inheritdoc/>
    /// <param name="userInput">Bytes the control wants to send.</param>
    public void Send(ReadOnlySpan<byte> userInput) => Post(userInput.ToArray());

    /// <inheritdoc/>
    /// <param name="columns">Column count (echo transport ignores it).</param>
    /// <param name="rows">Row count.</param>
    /// <param name="widthPixels">Pixel width.</param>
    /// <param name="heightPixels">Pixel height.</param>
    public void Resize(int columns, int rows, int widthPixels, int heightPixels)
    {
        // A real transport would send SIGWINCH / a channel window-change request.
    }

    /// <summary>Queues text as UTF-8 for the echo thread.</summary>
    /// <param name="text">Text to echo.</param>
    private void Post(string text) => Post(Encoding.UTF8.GetBytes(text));

    /// <summary>Queues bytes for the echo thread; drops them after <see cref="Stop"/>.</summary>
    /// <param name="bytes">Payload to echo.</param>
    private void Post(byte[] bytes)
    {
        try
        {
            _outbound.Add(bytes);
        }
        catch (InvalidOperationException)
        {
            // Stop() already completed the queue (window closing): dropping the
            // chunk is the correct behaviour, there is no peer left.
        }
    }

    /// <summary>Consumer loop: raises <see cref="DataReceived"/> per queued chunk.</summary>
    private void Pump()
    {
        foreach (var chunk in _outbound.GetConsumingEnumerable())
        {
            DataReceived?.Invoke(chunk);
        }
    }

    /// <summary>Stops the pipe.</summary>
    public void Dispose() => Stop();
}
