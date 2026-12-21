using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PDF_reader.Model
{
    public sealed class LibraryGroup
    {
        public string Title { get; }
        public IReadOnlyList<string> Items { get; }

        public LibraryGroup(string title, IReadOnlyList<string> items)
        {
            Title = title;
            Items = items;
        }
    }
}
