using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using PDF_reader.ViewModels;
using System;

namespace PDF_reader.Views
{
    public partial class MergeView : UserControl
    {
        private static readonly DataFormat<MergePageViewModel> PageFormat =
            DataFormat.CreateInProcessFormat<MergePageViewModel>("merge-page-item");

        private MergePageViewModel? _draggedPage;
        private PointerPressedEventArgs? _pressArgs;
        private Point _dragStartPoint;

        public MergeView()
        {
            InitializeComponent();
            DragDrop.SetAllowDrop(this, true);
            AddHandler(DragDrop.DragOverEvent, OnDragOver);
            AddHandler(DragDrop.DropEvent, OnDrop);
        }

        private void OnPagePointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (sender is Border border && border.Tag is MergePageViewModel pageVm)
            {
                _draggedPage = pageVm;
                _pressArgs = e;
                _dragStartPoint = e.GetPosition(this);
                e.Pointer.Capture(border);
            }
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);

            if (_draggedPage == null || _pressArgs == null) return;

            var currentPoint = e.GetPosition(this);
            var delta = currentPoint - _dragStartPoint;

            if (Math.Abs(delta.X) > 10 || Math.Abs(delta.Y) > 10)
            {
                var data = new DataTransfer();
                data.Add(DataTransferItem.Create(PageFormat, _draggedPage));

                _ = DragDrop.DoDragDropAsync(_pressArgs, data, DragDropEffects.Move);

                _draggedPage = null;
                _pressArgs = null;
                e.Pointer.Capture(null);
            }
        }

        private void OnDragOver(object? sender, DragEventArgs e)
        {
            e.DragEffects = e.DataTransfer.Contains(PageFormat)
                ? DragDropEffects.Move
                : DragDropEffects.None;
        }

        private void OnDrop(object? sender, DragEventArgs e)
        {
            if (!e.DataTransfer.Contains(PageFormat)) return;
            if (e.Source is not Control targetControl) return;

            var droppedPage = e.DataTransfer.TryGetValue(PageFormat);
            if (droppedPage == null || DataContext is not MergeViewModel vm) return;

            var targetBorder = targetControl.FindAncestorOfType<Border>();
            if (targetBorder?.Tag is MergePageViewModel targetPage)
            {
                int oldIndex = vm.Pages.IndexOf(droppedPage);
                int newIndex = vm.Pages.IndexOf(targetPage);

                if (oldIndex != -1 && newIndex != -1)
                {
                    vm.MovePage(oldIndex, newIndex);
                }
            }
        }
    }
}