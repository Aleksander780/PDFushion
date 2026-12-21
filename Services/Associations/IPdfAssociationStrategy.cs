using System.Threading.Tasks;

namespace PDF_reader.Services.Associations
{
    public interface IPdfAssociationStrategy
    {
        Task RegisterAsync();
        Task<bool> RequestDefaultAsync(string? samplePdfPath = null);
        Task<bool> IsDefaultAsync();
    }
}