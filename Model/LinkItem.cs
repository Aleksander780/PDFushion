using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PDF_reader.Model
{
    public sealed class LinkItem
    {
        public string Title { get; }
        public string Label { get; }
        public string Url { get; }

        public LinkItem(string title, string label, string url)
        {
            Title = title;
            Label = label;
            Url = url;
        }
    }
}
