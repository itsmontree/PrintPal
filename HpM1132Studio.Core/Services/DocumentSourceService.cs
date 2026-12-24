using PDFtoImage;
using SkiaSharp;

namespace HpM1132Studio.Core.Services;

public interface IDocumentSource : IDisposable
{
    string DisplayName { get; }
    string OriginalFilePath { get; }
    int PageCount { get; }
    bool IsPageLandscape(int oneBasedPageNumber);
    Task<SKBitmap> RenderPageAsync(int oneBasedPageNumber, int dpi, CancellationToken ct);
}

public sealed class PdfDocumentSource : IDocumentSource
{
    private readonly byte[] _pdfBytes;
    private readonly SemaphoreSlim _renderLock = new(1, 1);
    private readonly string? _tempFileToDelete;
    private readonly IReadOnlyList<System.Drawing.SizeF> _pageSizes;

    public string DisplayName { get; }
    public string OriginalFilePath { get; }
    public int PageCount { get; }

    public PdfDocumentSource(string filePath, string displayName, string? tempFileToDelete = null)
    {
        OriginalFilePath = filePath;
        DisplayName = displayName;
        _tempFileToDelete = tempFileToDelete;
        _pdfBytes = File.ReadAllBytes(filePath);
        using var ms = new MemoryStream(_pdfBytes, writable: false);
        _pageSizes = Conversion.GetPageSizes(ms).ToList();
        PageCount = _pageSizes.Count;
    }

    public bool IsPageLandscape(int oneBasedPageNumber)
    {
        if (oneBasedPageNumber < 1 || oneBasedPageNumber > _pageSizes.Count)
            return false;
        var sz = _pageSizes[oneBasedPageNumber - 1];
        return sz.Width > sz.Height;
    }

    public async Task<SKBitmap> RenderPageAsync(int oneBasedPageNumber, int dpi, CancellationToken ct)
    {
        if (oneBasedPageNumber < 1 || oneBasedPageNumber > PageCount)
            throw new ArgumentOutOfRangeException(nameof(oneBasedPageNumber));

        await _renderLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                using var ms = new MemoryStream(_pdfBytes, writable: false);
                return Conversion.ToImage(ms, page: oneBasedPageNumber - 1, options: new RenderOptions(Dpi: dpi));
            }, ct);
        }
        finally
        {
            _renderLock.Release();
        }
    }

    public void Dispose()
    {
        _renderLock.Dispose();
        if (!string.IsNullOrEmpty(_tempFileToDelete) && File.Exists(_tempFileToDelete))
        {
            try { File.Delete(_tempFileToDelete); } catch { }
        }
    }
}

public sealed class ImageCollectionDocumentSource : IDocumentSource
{
    private readonly IReadOnlyList<string> _imagePaths;
    private readonly bool?[] _landscapeCache;

    public string DisplayName { get; }
    public string OriginalFilePath { get; }
    public int PageCount => _imagePaths.Count;

    public ImageCollectionDocumentSource(IReadOnlyList<string> imagePaths)
    {
        if (imagePaths.Count == 0)
            throw new ArgumentException("At least one image is required.", nameof(imagePaths));

        _imagePaths = imagePaths;
        _landscapeCache = new bool?[imagePaths.Count];
        OriginalFilePath = imagePaths[0];
        DisplayName = imagePaths.Count == 1
            ? Path.GetFileName(imagePaths[0])
            : $"{Path.GetFileName(imagePaths[0])} (+{imagePaths.Count - 1})";
    }

    public bool IsPageLandscape(int oneBasedPageNumber)
    {
        if (oneBasedPageNumber < 1 || oneBasedPageNumber > _imagePaths.Count)
            return false;

        int idx = oneBasedPageNumber - 1;
        if (_landscapeCache[idx].HasValue)
            return _landscapeCache[idx]!.Value;

        using var codec = SKCodec.Create(_imagePaths[idx]);
        bool isLand = codec != null && codec.Info.Width > codec.Info.Height;
        _landscapeCache[idx] = isLand;
        return isLand;
    }

    public Task<SKBitmap> RenderPageAsync(int oneBasedPageNumber, int dpi, CancellationToken ct)
    {
        if (oneBasedPageNumber < 1 || oneBasedPageNumber > PageCount)
            throw new ArgumentOutOfRangeException(nameof(oneBasedPageNumber));

        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            var bitmap = SKBitmap.Decode(_imagePaths[oneBasedPageNumber - 1]);
            if (bitmap == null)
                throw new InvalidDataException($"Could not decode image: {_imagePaths[oneBasedPageNumber - 1]}");
            return bitmap;
        }, ct);
    }

    public void Dispose() { }
}

public sealed class CompositeDocumentSource : IDocumentSource
{
    private readonly IReadOnlyList<IDocumentSource> _sources;
    private readonly bool _ownsChildren;

    public string DisplayName { get; }
    public string OriginalFilePath { get; }
    public int PageCount { get; }

    public CompositeDocumentSource(IReadOnlyList<IDocumentSource> sources, bool ownsChildren = false)
    {
        if (sources == null || sources.Count == 0)
            throw new ArgumentException("At least one document source is required.", nameof(sources));

        _sources = sources;
        _ownsChildren = ownsChildren;
        OriginalFilePath = sources[0].OriginalFilePath;
        DisplayName = sources.Count == 1
            ? sources[0].DisplayName
            : $"{sources[0].DisplayName} (+{sources.Count - 1})";
        PageCount = sources.Sum(s => s.PageCount);
    }

    public bool IsPageLandscape(int oneBasedPageNumber)
    {
        if (oneBasedPageNumber < 1 || oneBasedPageNumber > PageCount)
            return false;

        int remaining = oneBasedPageNumber;
        foreach (var src in _sources)
        {
            if (remaining <= src.PageCount)
                return src.IsPageLandscape(remaining);
            remaining -= src.PageCount;
        }

        return false;
    }

    public Task<SKBitmap> RenderPageAsync(int oneBasedPageNumber, int dpi, CancellationToken ct)
    {
        if (oneBasedPageNumber < 1 || oneBasedPageNumber > PageCount)
            throw new ArgumentOutOfRangeException(nameof(oneBasedPageNumber));

        int remaining = oneBasedPageNumber;
        foreach (var src in _sources)
        {
            if (remaining <= src.PageCount)
                return src.RenderPageAsync(remaining, dpi, ct);
            remaining -= src.PageCount;
        }

        throw new ArgumentOutOfRangeException(nameof(oneBasedPageNumber));
    }

    public void Dispose()
    {
        if (_ownsChildren)
        {
            foreach (var src in _sources)
                src.Dispose();
        }
    }
}

public sealed class DocumentSourceService
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff", ".webp"
    };

    private readonly OfficeConverterService _officeConverter = new();

    public async Task<IDocumentSource> OpenAsync(
        IReadOnlyList<string> filePaths,
        IProgress<string>? statusProgress = null,
        CancellationToken ct = default)
    {
        if (filePaths == null || filePaths.Count == 0)
            throw new ArgumentException("No files provided.", nameof(filePaths));

        if (filePaths.Count == 1)
        {
            string path = filePaths[0];
            string ext = Path.GetExtension(path);

            if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                statusProgress?.Report("Loading PDF...");
                return await Task.Run(() => new PdfDocumentSource(path, Path.GetFileName(path)), ct);
            }

            if (OfficeConverterService.IsOfficeDocument(path))
            {
                statusProgress?.Report("Converting Office document to PDF...");
                string pdfPath = await _officeConverter.ConvertToPdfAsync(path, ct);
                return await Task.Run(() => new PdfDocumentSource(pdfPath, Path.GetFileName(path), pdfPath), ct);
            }

            if (ImageExtensions.Contains(ext))
            {
                return new ImageCollectionDocumentSource(filePaths);
            }

            throw new NotSupportedException($"Unsupported file type: {ext}");
        }

        if (filePaths.All(p => ImageExtensions.Contains(Path.GetExtension(p))))
        {
            return new ImageCollectionDocumentSource(filePaths);
        }

        throw new NotSupportedException("Multiple files are only supported for images.");
    }
}
