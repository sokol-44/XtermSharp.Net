namespace XtermSharp.Net.Avalonia.Bridge;

/// <summary>
/// Search progress for a status text ("3 of 17"): the 1-based index of the
/// currently selected match and the total match count.
/// </summary>
/// <remarks>
/// Deliberately BCL-only so view models never have to reference engine types.
/// </remarks>
/// <param name="Index">1-based position of the current match.</param>
/// <param name="Total">Total number of matches in scrollback plus screen.</param>
public readonly record struct SearchMatchInfo(int Index, int Total);
