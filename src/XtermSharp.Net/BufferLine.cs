#nullable disable // Vendored XtermSharp body: pre-nullable upstream code (see CONTRIBUTING.md).
//
// Note: does not handle combined, as this code uses Runes, rather than Utf16 encoded chars
//
using System;
using System.Collections.Generic;
using System.Diagnostics;
using NStack;

namespace XtermSharp.Net
{
    /// <summary>
    /// Represents a single mutable terminal buffer row and its cell content.
    /// </summary>
    [DebuggerDisplay("Line: {DebuggerDisplay}")]
    internal class BufferLine : IBufferLine
    {
        CharData[] data = Array.Empty<CharData>();

        /// <summary>
        /// Gets the number of columns in the line.
        /// </summary>
        public int Length => data.Length;

        /// <summary>
        /// Gets or sets a value indicating whether this line is a wrapped continuation of the previous line.
        /// </summary>
        public bool IsWrapped;

        /// <summary>
        /// Gets or sets shell-integration markers anchored to this line.
        /// </summary>
        // OSC 133 shell-integration markers anchored to this line (see ShellIntegrationMarker).
        public ShellIntegrationMarker Markers;

        /// <summary>
        /// Gets or sets the exit code reported by the last OSC 133;D command-end marker on this line; -1 when unknown.
        /// </summary>
        // Exit code reported by the last OSC 133;D on this line; -1 when unknown.
        public int CommandExitCode = -1;

        /// <summary>
        /// Initializes a new line filled with the specified character data.
        /// </summary>
        /// <param name="cols">The number of columns in the line.</param>
        /// <param name="fillCharData">The fill character data; defaults to <see cref="CharData.Null"/> when null.</param>
        /// <param name="isWrapped">Whether the line is wrapped from the previous line.</param>
        public BufferLine(int cols, CharData? fillCharData, bool isWrapped = false)
        {
            var fill = fillCharData ?? CharData.Null;

            data = new CharData[cols];
            for (int i = 0; i < cols; i++)
                data[i] = fill;
            this.IsWrapped = isWrapped;
        }

        /// <summary>
        /// Initializes a new line as a copy of another line.
        /// </summary>
        /// <param name="other">The source line to copy.</param>
        public BufferLine(BufferLine other)
        {
            data = new CharData[other.data.Length];
            other.data.CopyTo(data, 0);
            IsWrapped = other.IsWrapped;
            Markers = other.Markers;
            CommandExitCode = other.CommandExitCode;
        }

        /// <summary>
        /// Gets or sets the character data at the specified column.
        /// </summary>
        /// <param name="idx">The zero-based column index.</param>
        /// <returns>The character data at <paramref name="idx"/>.</returns>
        public CharData this[int idx]
        {
            get => data[idx];
            set
            {
                data[idx] = value;
            }
        }

        /// <summary>
        /// Gets the display width of the cell at the specified index.
        /// </summary>
        /// <param name="index">The zero-based column index.</param>
        /// <returns>The cell width.</returns>
        public int GetWidth(int index) => data[index].Width;

        /// <summary>
        /// Determines whether the specified cell contains content or non-default attributes.
        /// </summary>
        /// <param name="index">The zero-based column index.</param>
        /// <returns><c>true</c> when the cell has content; otherwise <c>false</c>.</returns>
        /// <remarks>
        /// An empty cell has no content, but other cells may differ in foreground/background from a truly empty cell.
        /// </remarks>
        // TODO: not sue this is completely right
        public bool HasContent(int index) => data[index].Code != 0 || data[index].Attribute != CharData.DefaultAttr;

        /// <summary>
        /// Determines whether any cell in the line has content.
        /// </summary>
        /// <returns><c>true</c> when any cell has content; otherwise <c>false</c>.</returns>
        public bool HasAnyContent()
        {
            for (int i = 0; i < data.Length; i++)
            {
                if (HasContent(i)) return true;
            }

            return false;
        }

        string DebuggerDisplay
        {
            get
            {
                return TranslateToString(true, 0, -1).ToString();
            }
        }

        /// <summary>
        /// Inserts blank cells at a position, shifting existing cells to the right within the right margin.
        /// </summary>
        /// <param name="pos">The insertion column.</param>
        /// <param name="n">The number of cells to insert.</param>
        /// <param name="rightMargin">The right margin (inclusive).</param>
        /// <param name="fillCharData">The fill character data.</param>
        public void InsertCells(int pos, int n, int rightMargin, CharData fillCharData)
        {
            var len = Math.Min(rightMargin + 1, Length);
            pos = pos % len;
            if (n < len - pos)
            {
                for (var i = len - pos - n - 1; i >= 0; --i)
                    data[pos + n + i] = data[pos + i];
                for (var i = 0; i < n; i++)
                    data[pos + i] = fillCharData;
            }
            else
            {
                for (var i = pos; i < len; ++i)
                    data[i] = fillCharData;
            }
        }

        /// <summary>
        /// Deletes cells at a position, shifting remaining cells left within the right margin.
        /// </summary>
        /// <param name="pos">The deletion column.</param>
        /// <param name="n">The number of cells to delete.</param>
        /// <param name="rightMargin">The right margin (inclusive).</param>
        /// <param name="fillCharData">The fill character data.</param>
        public void DeleteCells(int pos, int n, int rightMargin, CharData fillCharData)
        {
            var len = Math.Min(rightMargin + 1, Length);
            pos %= len;
            if (n < len - pos)
            {
                for (var i = 0; i < len - pos - n; ++i)
                    data[pos + i] = this[pos + n + i];
                for (var i = len - n; i < len; ++i)
                    data[i] = fillCharData;
            }
            else
            {
                for (var i = pos; i < len; ++i)
                    data[i] = fillCharData;
            }
        }

        /// <summary>
        /// Replaces a range of cells with the specified fill character data.
        /// </summary>
        /// <param name="start">The start column (inclusive).</param>
        /// <param name="end">The end column (exclusive).</param>
        /// <param name="fillCharData">The fill character data.</param>
        public void ReplaceCells(int start, int end, CharData fillCharData)
        {
            var len = Length;

            // CsSshClient vendor edit: clamp hostile erase indices (fuzz
            // crash-fa92132a4: ECH via unclamped cursor state reached ReplaceCells
            // with a negative start -> IndexOutOfRangeException). No exception may
            // escape the parser; out-of-range replaces become bounded no-ops.
            if (start < 0)
                start = 0;
            if (end > len)
                end = len;

            while (start < end && start < len)
                data[start++] = fillCharData;
        }

        /// <summary>
        /// Resizes the line to a new column count.
        /// </summary>
        /// <param name="cols">The new column count.</param>
        /// <param name="fillCharData">The fill character data for newly created cells.</param>
        public void Resize(int cols, CharData fillCharData)
        {
            var len = Length;
            if (cols == len)
                return;

            if (cols > len)
            {
                var newData = new CharData[cols];
                if (len > 0)
                    data.CopyTo(newData, 0);
                data = newData;
                for (int i = len; i < cols; i++)
                    data[i] = fillCharData;
            }
            else
            {
                if (cols > 0)
                {
                    var newData = new CharData[cols];
                    Array.Copy(data, newData, cols);
                    data = newData;
                }
                else
                {
                    data = Array.Empty<CharData>();
                }
            }
        }

        /// <summary>
        /// Fills the entire line with the specified character data.
        /// </summary>
        /// <param name="fillCharData">The fill character data.</param>
        public void Fill(CharData fillCharData)
        {
            var len = Length;
            for (int i = 0; i < len; i++)
                data[i] = fillCharData;
        }

        /// <summary>
        /// Copies content and metadata from another line.
        /// </summary>
        /// <param name="line">The source line.</param>
        public void CopyFrom(BufferLine line)
        {
            if (data.Length != line.Length)
                data = new CharData[line.Length];

            line.data.CopyTo(data, 0);

            IsWrapped = line.IsWrapped;
            Markers = line.Markers;
            CommandExitCode = line.CommandExitCode;
        }

        /// <summary>
        /// Merges shell-integration markers from a line that is being removed
        /// (wider reflow), so markers are never lost or duplicated. The last
        /// command-end exit code wins.
        /// </summary>
        /// <param name="other">The line whose shell-integration metadata is merged into this line.</param>
        public void MergeShellIntegrationFrom(BufferLine other)
        {
            Markers |= other.Markers;
            if ((other.Markers & ShellIntegrationMarker.CommandEnd) != 0)
                CommandExitCode = other.CommandExitCode;
        }

        /// <summary>
        /// Gets the trimmed display width of the line, excluding trailing empty cells.
        /// </summary>
        /// <returns>The trimmed line width in columns.</returns>
        public int GetTrimmedLength()
        {
            for (int i = data.Length - 1; i >= 0; --i)
                if (data[i].Code != 0)
                {
                    int width = 0;
                    for (int j = 0; j <= i; j++)
                        // CsSshClient vendor edit: upstream summed data[i].Width
                        // (typo for data[j]) - wrong whenever the last cell is wide
                        // or a zero-width spacer; selection/copy relies on this.
                        width += data[j].Width;
                    return width;
                }
            return 0;
        }

        /// <summary>
        /// Copies a range of cells from another line into this line.
        /// </summary>
        /// <param name="src">The source line.</param>
        /// <param name="srcCol">The source start column.</param>
        /// <param name="dstCol">The destination start column.</param>
        /// <param name="len">The number of cells to copy.</param>
        public void CopyCellsFrom(BufferLine src, int srcCol, int dstCol, int len)
        {
            // CsSshClient vendor edit: clamp hostile reflow indices before Array.Copy
            // (fuzz crash-a96495fe: resize/reflow drove srcCol+len past the source line ->
            // ArgumentException 'source array was not long enough'). No exception may
            // escape the parser; out-of-range copies become bounded no-ops.
            if (src == null || srcCol < 0 || dstCol < 0 || len <= 0)
                return;

            var srcCount = Math.Min(len, src.data.Length - srcCol);
            var dstCount = Math.Min(len, data.Length - dstCol);
            if (srcCount <= 0 || dstCount <= 0)
                return;

            Array.Copy(src.data, srcCol, data, dstCol, srcCount);
        }

        /// <summary>
        /// Converts a line range to a Unicode string.
        /// </summary>
        /// <param name="trimRight">Whether to trim trailing empty cells.</param>
        /// <param name="startCol">The start column (inclusive).</param>
        /// <param name="endCol">The end column (exclusive), or -1 for end of line.</param>
        /// <returns>The extracted string as a <see cref="ustring"/>.</returns>
        public ustring TranslateToString(bool trimRight = false, int startCol = 0, int endCol = -1)
        {
            if (endCol == -1)
                endCol = data.Length;
            if (trimRight)
            {
                // make sure endCol is not before startCol if we set it to the trimmed length
                endCol = Math.Max(Math.Min(endCol, GetTrimmedLength()), startCol);
            }

            // CsSshClient vendor edit: skip zero-width spacer cells behind wide
            // glyphs (their Null rune U+0200 would render as garbage in copy/paste
            // and text extraction); the wide glyph itself already counts 2 columns.
            // Also map null cells (Code 0) to spaces - their U+0200 placeholder
            // rune leaked into extracted text on erase/tab screens (vttest menu 2).
            var runes = new List<Rune>(endCol - startCol);
            for (int i = startCol; i < endCol && i < data.Length; i++)
            {
                if (data[i].Width == 0)
                    continue;
                runes.Add(data[i].Code == 0 ? (Rune)' ' : data[i].Rune);
            }

            return ustring.Make(runes.ToArray());
        }

        // ---- IBufferLine: read-only projection for renderers and hosts ----

        /// <inheritdoc />
        bool IBufferLine.IsWrapped => IsWrapped;

        /// <inheritdoc />
        BufferCell IBufferLine.this[int column] => new BufferCell(data[column], Markers, CommandExitCode);

        /// <inheritdoc />
        string IBufferLine.TranslateToString(bool trimRight, int startColumn, int endColumn) =>
            TranslateToString(trimRight, startColumn, endColumn).ToString();
    }
}
