using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PDF_reader.Model;
using PDF_reader.Services;
using PDF_reader.ViewModels;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace PDF_reader.Views
{
    public partial class MainView : UserControl
    {
        private static readonly IBrush SelectionBrush = new SolidColorBrush(Color.FromArgb(80, 0, 120, 215));

        private bool _isPanning = false;
        private Point _lastPointerPosition;
        private Vector _startOffset;

        private bool _isSelectingText = false;
        private Point _selectionStart;
        private readonly List<TextBlock> _textWordBlocks = new();
        private readonly HashSet<TextBlock> _selectedBlocks = new();

        private MainViewModel? _subscribedVm;

        public MainView()
        {
            InitializeComponent();

            DropZoneButton.AddHandler(DragDrop.DragOverEvent, OnDragOver);
            DropZoneButton.AddHandler(DragDrop.DropEvent, OnDrop);

            MainScrollViewer.AddHandler(PointerWheelChangedEvent, OnScrollViewerWheelChanged, RoutingStrategies.Tunnel);
            MainScrollViewer.AddHandler(PointerPressedEvent, OnViewerPointerPressed, RoutingStrategies.Tunnel);
            MainScrollViewer.AddHandler(PointerMovedEvent, OnViewerPointerMoved, RoutingStrategies.Tunnel);
            MainScrollViewer.AddHandler(PointerReleasedEvent, OnViewerPointerReleased, RoutingStrategies.Tunnel);
            MainScrollViewer.AddHandler(PointerCaptureLostEvent, OnViewerPointerCaptureLost, RoutingStrategies.Tunnel);

            DataContextChanged += OnDataContextChanged;

            if (PdfImage != null)
            {
                PdfImage.SizeChanged += (_, _) =>
                {
                    RebuildLinks();
                    RebuildTextLayer();
                };
            }

            if (LinksCanvas != null)
            {
                LinksCanvas.SizeChanged += (_, _) => RebuildLinks();
            }

            if (TextCanvas != null)
            {
                TextCanvas.SizeChanged += (_, _) => RebuildTextLayer();
                TextCanvas.PointerPressed += OnTextPointerPressed;
                TextCanvas.PointerMoved += OnTextPointerMoved;
                TextCanvas.PointerReleased += OnTextPointerReleased;
            }
        }

        private void OnDataContextChanged(object? sender, EventArgs e)
        {
            if (_subscribedVm != null)
            {
                _subscribedVm.PropertyChanged -= OnMainViewModelPropertyChanged;
                _subscribedVm = null;
            }

            if (DataContext is MainViewModel vm)
            {
                _subscribedVm = vm;
                vm.PropertyChanged += OnMainViewModelPropertyChanged;
            }
        }

        private void OnMainViewModelPropertyChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName is nameof(MainViewModel.CurrentPageImage)
                or nameof(MainViewModel.CurrentPageLinks)
                or nameof(MainViewModel.ZoomLevel)
                or nameof(MainViewModel.CurrentPageWidthPt)
                or nameof(MainViewModel.CurrentPageHeightPt)
                or nameof(MainViewModel.CurrentRotation))
            {
                RebuildLinks();
                RebuildTextLayer();
            }
            else if (args.PropertyName is nameof(MainViewModel.CurrentPageText))
            {
                RebuildTextLayer();
            }
        }

        private void OnDragOver(object? sender, DragEventArgs e)
        {
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        }

        private async void OnDrop(object? sender, DragEventArgs e)
        {
            if (!e.DataTransfer.Contains(DataFormat.File))
            {
                return;
            }

            var files = e.DataTransfer.TryGetFiles();
            var path = files?.FirstOrDefault()?.Path.LocalPath;

            if (string.IsNullOrEmpty(path) || !PdfDocumentModel.IsPdfFile(path))
            {
                return;
            }

            if (DataContext is not MainViewModel vm)
            {
                return;
            }

            e.Handled = true;

            try
            {
                await vm.OpenFileFromDropAsync(path);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($">>> [MainView] Ошибка drop: {ex.Message}");
            }
        }

        private void OnScrollViewerWheelChanged(object? sender, PointerWheelEventArgs e)
        {
            if (!e.KeyModifiers.HasFlag(KeyModifiers.Control))
            {
                return;
            }

            if (DataContext is not MainViewModel vm)
            {
                return;
            }

            double delta = e.Delta.Y > 0 ? 0.1 : -0.1;
            vm.ZoomByDelta(delta);
            e.Handled = true;
        }

        private void OnViewerPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (e.Source is Button)
            {
                return;
            }

            if (e.Source is Border { Tag: PdfLinkModel })
            {
                return;
            }

            if (e.Source is TextBlock)
            {
                return;
            }

            if (e.Source is Canvas canvas && canvas.Name == "TextCanvas")
            {
                return;
            }

            var point = e.GetCurrentPoint(MainScrollViewer);

            if (!point.Properties.IsLeftButtonPressed)
            {
                return;
            }

            _isPanning = true;
            _lastPointerPosition = e.GetPosition(MainScrollViewer);
            _startOffset = MainScrollViewer.Offset;
            e.Pointer.Capture(MainScrollViewer);
            e.Handled = true;
        }

        private void OnViewerPointerMoved(object? sender, PointerEventArgs e)
        {
            if (!_isPanning)
            {
                return;
            }

            var currentPos = e.GetPosition(MainScrollViewer);
            var delta = currentPos - _lastPointerPosition;

            double newX = _startOffset.X - delta.X;
            double newY = _startOffset.Y - delta.Y;

            MainScrollViewer.Offset = new Vector(Math.Max(0, newX), Math.Max(0, newY));
            e.Handled = true;
        }

        private void OnViewerPointerReleased(object? sender, PointerReleasedEventArgs e)
        {
            if (!_isPanning)
            {
                return;
            }

            _isPanning = false;
            e.Pointer.Capture(null);
            e.Handled = true;
        }

        private void OnViewerPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
        {
            _isPanning = false;
        }

        private static (double Scale, double OffsetX, double OffsetY) ComputeFit(
            double pageW, double pageH, double displayedW, double displayedH, int rotation)
        {
            bool swap = rotation == 90 || rotation == 270;
            double logicalW = swap ? pageH : pageW;
            double logicalH = swap ? pageW : pageH;

            double scale = Math.Min(displayedW / logicalW, displayedH / logicalH);
            double offsetX = (displayedW - logicalW * scale) / 2.0;
            double offsetY = (displayedH - logicalH * scale) / 2.0;

            return (scale, offsetX, offsetY);
        }

        private void RebuildLinks()
        {
            if (LinksCanvas == null || PdfImage == null)
            {
                return;
            }

            if (DataContext is not MainViewModel vm)
            {
                return;
            }

            LinksCanvas.Children.Clear();

            var img = vm.CurrentPageImage;

            if (img == null || vm.CurrentPageLinks.Count == 0)
            {
                return;
            }

            double displayedW = PdfImage.Bounds.Width;
            double displayedH = PdfImage.Bounds.Height;

            double pageW = vm.CurrentPageWidthPt;
            double pageH = vm.CurrentPageHeightPt;

            if (pageW <= 0 || pageH <= 0 || displayedW <= 0 || displayedH <= 0)
            {
                return;
            }

            int rotation = ((vm.CurrentRotation % 360) + 360) % 360;
            var (scale, offsetX, offsetY) = ComputeFit(pageW, pageH, displayedW, displayedH, rotation);

            foreach (var link in vm.CurrentPageLinks)
            {
                double x1 = link.X1 * scale;
                double x2 = link.X2 * scale;
                double top = (pageH - link.Y2) * scale;
                double bottom = (pageH - link.Y1) * scale;

                var (rx, ry, rw, rh) = PdfRenderService.RotateRect(
                    (float)x1, (float)top, (float)x2, (float)bottom,
                    (float)(pageW * scale), (float)(pageH * scale),
                    rotation);

                double left = offsetX + rx;
                double t = offsetY + ry;
                double width = rw;
                double height = rh;

                if (width <= 0 || height <= 0)
                {
                    continue;
                }

                var border = new Border
                {
                    Width = width,
                    Height = height,
                    Background = Brushes.Transparent,
                    Cursor = new Cursor(StandardCursorType.Hand),
                    Tag = link
                };

                if (!string.IsNullOrWhiteSpace(link.Uri))
                {
                    ToolTip.SetTip(border, $"Открыть: {link.Uri}\nПКМ — меню");
                }
                else if (link.TargetPageIndex is int targetTip)
                {
                    ToolTip.SetTip(border, $"Перейти к странице {targetTip + 1}\nПКМ — меню");
                }

                if (!string.IsNullOrWhiteSpace(link.Uri))
                {
                    var menu = new ContextMenu();
                    var itemOpen = new MenuItem { Header = "Открыть в браузере" };
                    itemOpen.Click += (_, _) => OpenUri(link.Uri!);
                    menu.Items.Add(itemOpen);

                    var itemCopy = new MenuItem { Header = "Копировать ссылку" };
                    itemCopy.Click += async (_, _) =>
                    {
                        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                        if (clipboard != null)
                        {
                            await clipboard.SetTextAsync(link.Uri!);
                        }
                    };
                    menu.Items.Add(itemCopy);

                    border.ContextMenu = menu;
                }
                else if (link.TargetPageIndex is int target)
                {
                    var menu = new ContextMenu();
                    var itemGo = new MenuItem { Header = $"Перейти к стр. {target + 1}" };
                    itemGo.Click += async (_, _) =>
                    {
                        if (DataContext is MainViewModel vm2)
                        {
                            await vm2.GoToPageAsync(target);
                        }
                    };
                    menu.Items.Add(itemGo);

                    border.ContextMenu = menu;
                }

                border.PointerPressed += OnLinkPressed;

                Canvas.SetLeft(border, left);
                Canvas.SetTop(border, t);
                LinksCanvas.Children.Add(border);
            }
        }

        private void OpenUri(string uri)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = uri,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[OpenUri] {ex.Message}");
            }
        }

        private void OnLinkPressed(object? sender, PointerPressedEventArgs e)
        {
            if (sender is not Border { Tag: PdfLinkModel link })
            {
                return;
            }

            var point = e.GetCurrentPoint(this);

            if (!point.Properties.IsLeftButtonPressed)
            {
                return;
            }

            e.Handled = true;

            if (!string.IsNullOrWhiteSpace(link.Uri))
            {
                OpenUri(link.Uri);
                return;
            }

            if (link.TargetPageIndex is int target && DataContext is MainViewModel vm)
            {
                _ = vm.GoToPageAsync(target);
            }
        }

        private void RebuildTextLayer()
        {
            if (TextCanvas == null || PdfImage == null)
            {
                return;
            }

            if (DataContext is not MainViewModel vm)
            {
                return;
            }

            TextCanvas.Children.Clear();
            _textWordBlocks.Clear();
            _selectedBlocks.Clear();

            var img = vm.CurrentPageImage;
            var text = vm.CurrentPageText;

            if (img == null || text == null || !text.HasText)
            {
                return;
            }

            double displayedW = PdfImage.Bounds.Width;
            double displayedH = PdfImage.Bounds.Height;

            double pageW = vm.CurrentPageWidthPt;
            double pageH = vm.CurrentPageHeightPt;

            if (pageW <= 0 || pageH <= 0 || displayedW <= 0 || displayedH <= 0)
            {
                return;
            }

            int rotation = ((vm.CurrentRotation % 360) + 360) % 360;
            var (scale, offsetX, offsetY) = ComputeFit(pageW, pageH, displayedW, displayedH, rotation);

            var linkRects = BuildLinkRects(vm, pageW, pageH, scale, offsetX, offsetY, rotation);

            foreach (var line in text.Lines)
            {
                foreach (var word in line.Words)
                {
                    double x1 = word.X * scale;
                    double x2 = (word.X + word.Width) * scale;
                    double top = (pageH - (word.Y + word.Height)) * scale;
                    double bottom = (pageH - word.Y) * scale;

                    var (rx, ry, rw, rh) = PdfRenderService.RotateRect(
                        (float)x1, (float)top, (float)x2, (float)bottom,
                        (float)(pageW * scale), (float)(pageH * scale),
                        rotation);

                    double left = offsetX + rx;
                    double t = offsetY + ry;
                    double width = rw;
                    double height = rh;

                    if (width <= 0 || height <= 0)
                    {
                        continue;
                    }

                    bool overlapsLink = false;

                    foreach (var lr in linkRects)
                    {
                        if (left < lr.Right && left + width > lr.Left &&
                            t < lr.Bottom && t + height > lr.Top)
                        {
                            overlapsLink = true;
                            break;
                        }
                    }

                    if (overlapsLink)
                    {
                        continue;
                    }

                    var tb = new TextBlock
                    {
                        Text = word.Text,
                        FontSize = Math.Max(1, height * 0.85),
                        Foreground = Brushes.Transparent,
                        Background = Brushes.Transparent,
                        Width = width,
                        Height = height,
                        TextTrimming = TextTrimming.None,
                        TextWrapping = TextWrapping.NoWrap,
                        Cursor = new Cursor(StandardCursorType.Ibeam),
                        Tag = word
                    };

                    if (rotation != 0)
                    {
                        tb.RenderTransform = new RotateTransform(rotation);
                        tb.RenderTransformOrigin = RelativePoint.Center;
                    }

                    Canvas.SetLeft(tb, left);
                    Canvas.SetTop(tb, t);

                    TextCanvas.Children.Add(tb);
                    _textWordBlocks.Add(tb);
                }
            }
        }

        private readonly record struct LinkRect(double Left, double Top, double Right, double Bottom);

        private static List<LinkRect> BuildLinkRects(
            MainViewModel vm,
            double pageW,
            double pageH,
            double scale,
            double offsetX,
            double offsetY,
            int rotation)
        {
            var result = new List<LinkRect>();

            if (vm.CurrentPageLinks.Count == 0)
            {
                return result;
            }

            foreach (var link in vm.CurrentPageLinks)
            {
                double x1 = link.X1 * scale;
                double x2 = link.X2 * scale;
                double top = (pageH - link.Y2) * scale;
                double bottom = (pageH - link.Y1) * scale;

                var (rx, ry, rw, rh) = PdfRenderService.RotateRect(
                    (float)x1, (float)top, (float)x2, (float)bottom,
                    (float)(pageW * scale), (float)(pageH * scale),
                    rotation);

                double left = offsetX + rx;
                double t = offsetY + ry;
                double width = rw;
                double height = rh;

                if (width <= 0 || height <= 0)
                {
                    continue;
                }

                result.Add(new LinkRect(left, t, left + width, t + height));
            }

            return result;
        }

        private void OnTextPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            var point = e.GetCurrentPoint(this);

            if (!point.Properties.IsLeftButtonPressed)
            {
                return;
            }

            ClearSelection();

            _isSelectingText = true;
            _selectionStart = e.GetPosition(TextCanvas);
            e.Pointer.Capture(TextCanvas);
            e.Handled = true;
        }

        private void OnTextPointerMoved(object? sender, PointerEventArgs e)
        {
            if (!_isSelectingText)
            {
                return;
            }

            Point current = e.GetPosition(TextCanvas);
            UpdateSelection(_selectionStart, current);
            e.Handled = true;
        }

        private void OnTextPointerReleased(object? sender, PointerReleasedEventArgs e)
        {
            if (!_isSelectingText)
            {
                return;
            }

            _isSelectingText = false;
            e.Pointer.Capture(null);

            CopySelectedText();
            e.Handled = true;
        }

        private void ClearSelection()
        {
            foreach (var block in _selectedBlocks)
            {
                block.Background = Brushes.Transparent;
            }

            _selectedBlocks.Clear();
        }

        private void UpdateSelection(Point start, Point end)
        {
            double minX = Math.Min(start.X, end.X);
            double maxX = Math.Max(start.X, end.X);
            double minY = Math.Min(start.Y, end.Y);
            double maxY = Math.Max(start.Y, end.Y);

            foreach (var block in _textWordBlocks)
            {
                double left = Canvas.GetLeft(block);
                double top = Canvas.GetTop(block);
                double width = block.Width;
                double height = block.Height;

                bool intersects = left < maxX
                    && left + width > minX
                    && top < maxY
                    && top + height > minY;

                if (intersects)
                {
                    if (!_selectedBlocks.Contains(block))
                    {
                        block.Background = SelectionBrush;
                        _selectedBlocks.Add(block);
                    }
                }
                else
                {
                    if (_selectedBlocks.Contains(block))
                    {
                        block.Background = Brushes.Transparent;
                        _selectedBlocks.Remove(block);
                    }
                }
            }
        }

        private async void CopySelectedText()
        {
            if (_selectedBlocks.Count == 0)
            {
                return;
            }

            var selected = _textWordBlocks
                .Select((block, index) => new { block, index })
                .Where(x => _selectedBlocks.Contains(x.block))
                .OrderBy(x => x.index)
                .Select(x => x.block.Text)
                .Where(t => !string.IsNullOrEmpty(t));

            string text = string.Join(" ", selected);

            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;

            if (clipboard == null)
            {
                return;
            }

            try
            {
                await clipboard.SetTextAsync(text);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CopySelectedText] {ex.Message}");
            }
        }

        private void OnThumbnailLoaded(object? sender, RoutedEventArgs e)
        {
            if (sender is not Button button)
            {
                return;
            }

            if (button.DataContext is not PageThumbnailViewModel thumb)
            {
                return;
            }

            if (DataContext is not MainViewModel vm)
            {
                return;
            }

            vm.QueueThumbnailRender(thumb);
            button.DetachedFromVisualTree -= OnThumbnailUnloaded;
            button.DetachedFromVisualTree += OnThumbnailUnloaded;
        }

        private void OnThumbnailUnloaded(object? sender, VisualTreeAttachmentEventArgs e)
        {
            if (sender is not Button button)
            {
                return;
            }

            if (button.DataContext is not PageThumbnailViewModel thumb)
            {
                return;
            }

            if (DataContext is not MainViewModel vm)
            {
                return;
            }

            button.DetachedFromVisualTree -= OnThumbnailUnloaded;
            vm.UnloadThumbnail(thumb);
        }
    }
}