using System;
using System.IO;
using SkiaSharp;

namespace XtermSharp.Net.Skia.Fonts;

/// <summary>
/// Framework-neutral font input. The renderer accepts only bytes or a stream factory
/// (no file paths, no <see cref="SKTypeface"/>/<see cref="SKData"/> escape hatches).
/// The renderer copies bytes and owns created native Skia objects.
/// </summary>
public sealed class TerminalFontSource
{
    private readonly ReadOnlyMemory<byte> _bytes;
    private readonly Func<Stream>? _streamFactory;

    private TerminalFontSource(ReadOnlyMemory<byte> bytes)
    {
        _bytes = bytes;
        _streamFactory = null;
    }

    private TerminalFontSource(Func<Stream> streamFactory)
    {
        _bytes = default;
        _streamFactory = streamFactory;
    }

    /// <summary>Creates a source from font bytes. Bytes are copied by the renderer before parse.</summary>
    public static TerminalFontSource FromBytes(ReadOnlyMemory<byte> bytes)
    {
        if (bytes.IsEmpty)
        {
            throw new ArgumentException("Font bytes must not be empty.", nameof(bytes));
        }

        return new TerminalFontSource(bytes);
    }

    /// <summary>
    /// Creates a source from a stream factory. The factory is invoked when the font is loaded;
    /// the returned stream is read fully and disposed by the renderer.
    /// </summary>
    public static TerminalFontSource FromStreamFactory(Func<Stream> streamFactory)
    {
        ArgumentNullException.ThrowIfNull(streamFactory);
        return new TerminalFontSource(streamFactory);
    }

    /// <summary>
    /// Loads an <see cref="SKTypeface"/> from this source. Caller owns the returned typeface.
    /// </summary>
    internal SKTypeface LoadTypeface(int maxBytes)
    {
        if (maxBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBytes));
        }

        if (_streamFactory is not null)
        {
            using var stream = _streamFactory();
            if (stream is null)
            {
                throw new InvalidOperationException("Font stream factory returned null.");
            }

            var bytes = ReadAllBytes(stream, maxBytes);
            return CreateTypeface(bytes);
        }

        if (_bytes.Length > maxBytes)
        {
            throw new InvalidOperationException($"Font payload exceeds maximum size ({_bytes.Length} > {maxBytes}).");
        }

        return CreateTypeface(_bytes);
    }

    private static byte[] ReadAllBytes(Stream stream, int maxBytes)
    {
        if (stream.CanSeek)
        {
            var remaining = stream.Length - stream.Position;
            if (remaining > maxBytes)
            {
                throw new InvalidOperationException($"Font stream exceeds maximum size ({remaining} > {maxBytes}).");
            }
        }

        using var ms = new MemoryStream(stream.CanSeek ? (int)Math.Min(stream.Length - stream.Position, maxBytes) : 0);
        var buffer = new byte[16 * 1024];
        int read;
        var total = 0;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > maxBytes)
            {
                throw new InvalidOperationException($"Font stream exceeds maximum size ({total} > {maxBytes}).");
            }

            ms.Write(buffer, 0, read);
        }

        if (total == 0)
        {
            throw new InvalidOperationException("Font stream was empty.");
        }

        return ms.ToArray();
    }

    private static SKTypeface CreateTypeface(ReadOnlyMemory<byte> bytes)
    {
        if (bytes.IsEmpty)
        {
            throw new InvalidOperationException("Font payload was empty.");
        }

        using var data = SKData.CreateCopy(bytes.Span);
        var typeface = SKTypeface.FromData(data);
        if (typeface is null)
        {
            throw new InvalidOperationException("Failed to parse font typeface.");
        }

        return typeface;
    }
}
