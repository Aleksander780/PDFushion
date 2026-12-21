using PDF_reader.Services.Associations;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public class PdfAssociationService 
    {
        private readonly IPdfAssociationStrategy _strategy;

        public PdfAssociationService()
        {
            _strategy = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? new WindowsPdfAssociationStrategy() : new LinuxPdfAssociationStrategy();
        }

        public Task RegisterAsync() => _strategy.RegisterAsync();

        public Task<bool> RequestDefaultAsync(string? samplePdfPath = null) => _strategy.RequestDefaultAsync(samplePdfPath);

        public Task<bool> IsDefaultAsync() => _strategy.IsDefaultAsync();

        public static bool IsSamplePdf(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string name = Path.GetFileName(path);
            return name.StartsWith("pdfushion_sample_", System.StringComparison.OrdinalIgnoreCase);
        }
    }
}