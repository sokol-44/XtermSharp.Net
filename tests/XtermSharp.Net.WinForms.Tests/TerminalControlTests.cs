using System;
using System.Drawing;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.WinForms.Controls;

namespace XtermSharp.Net.WinForms.Tests;

/// <summary>
/// WinForms control geometry, font/DPI metrics and resize propagation, exercised
/// on a real STA control handle (the WinForms counterpart of Avalonia's
/// <c>TerminalControlTests</c> geometry/font coverage).
/// </summary>
public sealed class TerminalControlTests
{
    /// <summary>
    /// First real size must report the actual viewport (not the engine's 80x24
    /// default) so the remote PTY receives the real window size.
    /// </summary>
    [Fact]
    public void FirstRealSize_ReportsActualSizeNotDefault80x24()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            var resize = Assert.Single(transport.Resizes);
            Assert.NotEqual(80, resize.Columns);
            Assert.True(resize.Columns > 2, $"cols={resize.Columns}");
            Assert.True(resize.Rows > 1, $"rows={resize.Rows}");
            lock (bridge.AcquireLock())
            {
                Assert.Equal(resize.Columns, bridge.Terminal.Cols);
                Assert.Equal(resize.Rows, bridge.Terminal.Rows);
            }
        }, width: 300, height: 200);
    }

    /// <summary>Control size derives a grid consistent with the renderer cell metrics.</summary>
    [Fact]
    public void Resize_ResizesGrid_ToFitPixels()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            lock (bridge.AcquireLock())
            {
                Assert.True(bridge.Terminal.Cols >= 40, $"cols={bridge.Terminal.Cols}");
                Assert.True(bridge.Terminal.Rows >= 20, $"rows={bridge.Terminal.Rows}");
                Assert.True(bridge.Terminal.Cols <= 200);
                Assert.True(bridge.Terminal.Rows <= 100);
            }

            var (cellWidth, cellHeight) = control.CellMetrics;
            Assert.True(cellWidth > 0 && cellHeight > 0);
        }, width: 800, height: 600);
    }

    /// <summary>Resizing within the same cell bucket must not re-notify the remote.</summary>
    [Fact]
    public void Resize_SameGrid_DoesNotNotifyAgain()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            var initial = Assert.Single(transport.Resizes);
            int colsBefore;
            int rowsBefore;
            lock (bridge.AcquireLock())
            {
                colsBefore = bridge.Terminal.Cols;
                rowsBefore = bridge.Terminal.Rows;
            }

            control.Size = new Size(641, 480);
            control.CreateControl();

            Assert.Single(transport.Resizes);
            lock (bridge.AcquireLock())
            {
                Assert.Equal(colsBefore, bridge.Terminal.Cols);
                Assert.Equal(rowsBefore, bridge.Terminal.Rows);
            }

            Assert.Equal(initial.Columns, colsBefore);
            Assert.Equal(initial.Rows, rowsBefore);
        }, width: 640, height: 480);
    }

    /// <summary>A degenerate/collapsed size must not resize the engine or notify the transport.</summary>
    [Fact]
    public void DegenerateSize_DoesNotResizeOrNotify()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            Assert.Single(transport.Resizes);
            int colsBefore;
            int rowsBefore;
            lock (bridge.AcquireLock())
            {
                colsBefore = bridge.Terminal.Cols;
                rowsBefore = bridge.Terminal.Rows;
            }

            control.Size = new Size(0, 0);

            Assert.Single(transport.Resizes);
            lock (bridge.AcquireLock())
            {
                Assert.Equal(colsBefore, bridge.Terminal.Cols);
                Assert.Equal(rowsBefore, bridge.Terminal.Rows);
                Assert.True(colsBefore > 2);
                Assert.True(rowsBefore > 1);
            }
        }, width: 640, height: 480);
    }

    /// <summary>Active resize notifies the transport with the new pixel dimensions.</summary>
    [Fact]
    public void Resize_NotifiesTransport_WithPixels()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            control.Size = new Size(320, 200);
            var resize = transport.Resizes[^1];
            Assert.Equal(320, resize.WidthPixels);
            Assert.Equal(200, resize.HeightPixels);
            lock (bridge.AcquireLock())
            {
                Assert.Equal(resize.Columns, bridge.Terminal.Cols);
                Assert.Equal(resize.Rows, bridge.Terminal.Rows);
            }
        }, width: 640, height: 480);
    }

    /// <summary>Default/legacy bundled font family resolves to the universal face with metrics.</summary>
    [Fact]
    public void ResolvedFontDescription_ReportsBundledFaceAndMetrics()
    {
        using var bridge = new TerminalBridge();
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            Assert.Contains("family=", control.ResolvedFontDescription, StringComparison.Ordinal);
            Assert.Contains("source=", control.ResolvedFontDescription, StringComparison.Ordinal);
            Assert.Contains("cell=", control.ResolvedFontDescription, StringComparison.Ordinal);
            Assert.Contains("source=bundled:universal", control.ResolvedFontDescription, StringComparison.Ordinal);
        }, fontFamily: "Inconsolata");
    }

    /// <summary>Unknown family names fall back to the system chain instead of throwing.</summary>
    [Fact]
    public void UnknownFontFamily_FallsBackToSystemChain()
    {
        using var bridge = new TerminalBridge();
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            Assert.Contains("source=system:", control.ResolvedFontDescription, StringComparison.Ordinal);
        }, fontFamily: "No Such Terminal Face");
    }

    /// <summary>Changing font size rebuilds metrics and re-notifies the grid size.</summary>
    [Fact]
    public void FontSizeChange_RebuildsMetricsAndResizes()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            var descriptionBefore = control.ResolvedFontDescription;
            var resizeCountBefore = transport.Resizes.Count;
            int colsBefore;
            lock (bridge.AcquireLock())
            {
                colsBefore = bridge.Terminal.Cols;
            }

            control.FontSize = 20;

            Assert.NotEqual(descriptionBefore, control.ResolvedFontDescription);
            Assert.Contains("size=20", control.ResolvedFontDescription, StringComparison.Ordinal);
            Assert.True(transport.Resizes.Count > resizeCountBefore);
            lock (bridge.AcquireLock())
            {
                Assert.True(bridge.Terminal.Cols < colsBefore, $"cols before={colsBefore} after={bridge.Terminal.Cols}");
            }
        }, width: 640, height: 480);
    }

    /// <summary>RefreshDpiMetrics without a DPI change is a stable no-op re-sync.</summary>
    [Fact]
    public void RefreshDpiMetrics_WithoutDpiChange_KeepsGridAndDoesNotRenotify()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            int colsBefore;
            int rowsBefore;
            lock (bridge.AcquireLock())
            {
                colsBefore = bridge.Terminal.Cols;
                rowsBefore = bridge.Terminal.Rows;
            }

            control.RefreshDpiMetrics();

            Assert.Single(transport.Resizes);
            lock (bridge.AcquireLock())
            {
                Assert.Equal(colsBefore, bridge.Terminal.Cols);
                Assert.Equal(rowsBefore, bridge.Terminal.Rows);
            }
        }, width: 640, height: 480);
    }
}
