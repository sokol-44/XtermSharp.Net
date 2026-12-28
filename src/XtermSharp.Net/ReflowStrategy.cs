#nullable disable // Vendored XtermSharp body: pre-nullable upstream code (see CONTRIBUTING.md).
using System.Collections.Generic;

namespace XtermSharp.Net
{
    /// <summary>
    /// Base strategy for reflowing terminal buffer content when column width changes.
    /// </summary>
    abstract class ReflowStrategy
    {
        /// <summary>
        /// Initializes a new reflow strategy for the specified buffer.
        /// </summary>
        /// <param name="buffer">The buffer to reflow.</param>
        protected ReflowStrategy(Buffer buffer)
        {
            this.Buffer = buffer;
        }

        /// <summary>
        /// Gets the buffer being reflowed.
        /// </summary>
        public Buffer Buffer { get; }

        /// <summary>
        /// Reflows buffer content for a new terminal size.
        /// </summary>
        /// <param name="newCols">The new column count.</param>
        /// <param name="newRows">The new row count.</param>
        /// <param name="oldCols">The previous column count.</param>
        /// <param name="oldRows">The previous row count.</param>
        public abstract void Reflow(int newCols, int newRows, int oldCols, int oldRows);

        /// <summary>
        /// Gets the effective trimmed length of a wrapped line in a circular buffer list.
        /// </summary>
        /// <param name="lines">The buffer lines.</param>
        /// <param name="row">The row index.</param>
        /// <param name="cols">The current column count.</param>
        /// <returns>The effective line length in columns.</returns>
        protected static int GetWrappedLineTrimmedLength(CircularList<BufferLine> lines, int row, int cols)
        {
            return GetWrappedLineTrimmedLength(lines[row], row == lines.Length - 1 ? null : lines[row + 1], cols);
        }

        /// <summary>
        /// Gets the effective trimmed length of a wrapped line in a list.
        /// </summary>
        /// <param name="lines">The buffer lines.</param>
        /// <param name="row">The row index.</param>
        /// <param name="cols">The current column count.</param>
        /// <returns>The effective line length in columns.</returns>
        protected static int GetWrappedLineTrimmedLength(List<BufferLine> lines, int row, int cols)
        {
            return GetWrappedLineTrimmedLength(lines[row], row == lines.Count - 1 ? null : lines[row + 1], cols);
        }

        /// <summary>
        /// Gets the effective trimmed length of a wrapped line, accounting for wide-character boundary cases.
        /// </summary>
        /// <param name="line">The current line.</param>
        /// <param name="nextLine">The next line, or <c>null</c> when this is the last wrapped segment.</param>
        /// <param name="cols">The current column count.</param>
        /// <returns>The effective line length in columns.</returns>
        protected static int GetWrappedLineTrimmedLength(BufferLine line, BufferLine nextLine, int cols)
        {
            // If this is the last row in the wrapped line, get the actual trimmed length
            if (nextLine == null)
            {
                return line.GetTrimmedLength();
            }

            // Detect whether the following line starts with a wide character and the end of the current line
            // is null, if so then we can be pretty sure the null character should be excluded from the line
            // length]
            bool endsInNull = !(line.HasContent(cols - 1)) && line.GetWidth(cols - 1) == 1;
            bool followingLineStartsWithWide = nextLine.GetWidth(0) == 2;

            if (endsInNull && followingLineStartsWithWide)
            {
                return cols - 1;
            }

            return cols;
        }
    }
}
