using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Data;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using PDF_reader.Model;
using System;
using System.Collections.Generic;
using System.Text;

namespace PDF_reader.Services
{
    internal sealed class WordListener : ITextExtractionStrategy
    {
        private readonly List<PdfTextLine> _lines = new();
        private readonly List<PdfTextWord> _currentWords = new();
        private readonly StringBuilder _resultantText = new();

        private double _currentBaselineY = double.NaN;
        private double _currentLineHeight = 0;

        private readonly StringBuilder _currentWordText = new();
        private double _currentWordStartX = double.NaN;
        private double _currentWordStartY = double.NaN;
        private double _currentWordHeight = 0;
        private double _lastWordEndX = double.NaN;
        private double _lastWordEndY = double.NaN;

        public IReadOnlyList<PdfTextLine> Lines => _lines;

        public void EventOccurred(IEventData data, EventType type)
        {
            if (type != EventType.RENDER_TEXT)
            {
                return;
            }

            if (data is not TextRenderInfo info)
            {
                return;
            }

            string text = info.GetText();

            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            _resultantText.Append(text);

            var baseline = info.GetBaseline();
            var ascent = info.GetAscentLine();
            var descent = info.GetDescentLine();

            double x1 = baseline.GetStartPoint().Get(0);
            double x2 = baseline.GetEndPoint().Get(0);
            double y1 = descent.GetStartPoint().Get(1);
            double y2 = ascent.GetStartPoint().Get(1);

            double width = x2 - x1;
            double height = y2 - y1;

            if (width <= 0 || height <= 0)
            {
                return;
            }

            double baselineY = baseline.GetStartPoint().Get(1);

            if (double.IsNaN(_currentBaselineY))
            {
                _currentBaselineY = baselineY;
                _currentLineHeight = height;
            }
            else
            {
                double tolerance = Math.Max(_currentLineHeight, height) * 0.5;

                if (Math.Abs(baselineY - _currentBaselineY) > tolerance)
                {
                    FlushWord();
                    FlushLine();
                    _currentBaselineY = baselineY;
                    _currentLineHeight = height;
                }
            }

            bool shouldAppend = false;

            if (!double.IsNaN(_lastWordEndX) && !double.IsNaN(_lastWordEndY))
            {
                double gapX = x1 - _lastWordEndX;
                double gapY = Math.Abs(baselineY - _lastWordEndY);
                double maxGap = Math.Max(_currentWordHeight, height) * 0.8;

                if (gapX >= 0 && gapX <= maxGap && gapY <= maxGap)
                {
                    shouldAppend = true;
                }
            }

            if (shouldAppend && _currentWordText.Length > 0)
            {
                _currentWordText.Append(text);
                _currentWordHeight = Math.Max(_currentWordHeight, height);
                _lastWordEndX = x2;
                _lastWordEndY = baselineY;
            }
            else
            {
                FlushWord();

                _currentWordText.Clear();
                _currentWordText.Append(text);
                _currentWordStartX = x1;
                _currentWordStartY = y1;
                _currentWordHeight = height;
                _lastWordEndX = x2;
                _lastWordEndY = baselineY;
            }
        }

        public ICollection<EventType> GetSupportedEvents()
        {
            return new[] { EventType.RENDER_TEXT };
        }

        public string GetResultantText()
        {
            return _resultantText.ToString();
        }

        public void FlushLine()
        {
            FlushWord();

            if (_currentWords.Count == 0)
            {
                return;
            }

            _lines.Add(new PdfTextLine(new List<PdfTextWord>(_currentWords)));
            _currentWords.Clear();
        }

        public void FlushWord()
        {
            if (_currentWordText.Length == 0)
            {
                return;
            }

            double width = _lastWordEndX - _currentWordStartX;

            if (width <= 0)
            {
                _currentWordText.Clear();
                _lastWordEndX = double.NaN;
                _lastWordEndY = double.NaN;
                return;
            }

            _currentWords.Add(new PdfTextWord(
                _currentWordText.ToString(),
                _currentWordStartX,
                _currentWordStartY,
                width,
                _currentWordHeight));

            _currentWordText.Clear();
            _currentWordStartX = double.NaN;
            _currentWordStartY = double.NaN;
            _currentWordHeight = 0;
            _lastWordEndX = double.NaN;
            _lastWordEndY = double.NaN;
        }
    }
}