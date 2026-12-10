using System;
using System.Collections.Generic;
using XtermSharp.Net;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Minimal <see cref="ITerminalTransport"/> fake: records what the control sends
/// and resizes, and lets a test raise inbound bytes or a disconnect on demand.
/// No socket, no SSH — the bridge is exercised in isolation.
/// </summary>
public sealed class FakeTransport : ITerminalTransport
{
    /// <summary>Every payload passed to <see cref="Send"/>, copied out of the span.</summary>
    public List<byte[]> Sent { get; } = [];

    /// <summary>Every resize notification, in call order.</summary>
    public List<(int Columns, int Rows, int WidthPixels, int HeightPixels)> Resizes { get; } = [];

    /// <summary>Raised for simulated remote output.</summary>
    public event Action<ReadOnlyMemory<byte>>? DataReceived;

    /// <summary>Raised for a simulated transport closure.</summary>
    public event Action? Disconnected;

    /// <summary>Simulates inbound remote bytes (parser thread equivalent).</summary>
    /// <param name="data">Output chunk.</param>
    public void Emit(byte[] data) => DataReceived?.Invoke(data);

    /// <summary>Simulates the transport closing.</summary>
    public void Drop() => Disconnected?.Invoke();

    /// <inheritdoc/>
    /// <param name="userInput">Bytes the control wants sent.</param>
    public void Send(ReadOnlySpan<byte> userInput) => Sent.Add(userInput.ToArray());

    /// <inheritdoc/>
    /// <param name="columns">Requested column count.</param>
    /// <param name="rows">Requested row count.</param>
    /// <param name="widthPixels">Pixel width.</param>
    /// <param name="heightPixels">Pixel height.</param>
    public void Resize(int columns, int rows, int widthPixels, int heightPixels)
        => Resizes.Add((columns, rows, widthPixels, heightPixels));
}
