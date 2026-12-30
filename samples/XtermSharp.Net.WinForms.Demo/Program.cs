using System;
using System.Windows.Forms;

namespace XtermSharp.Net.WinForms.Demo;

/// <summary>Entry point for the WinForms echo sample.</summary>
internal static class Program
{
    /// <summary>Starts the sample application.</summary>
    /// <param name="args">Command-line arguments (unused).</param>
    [STAThread]
    public static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
