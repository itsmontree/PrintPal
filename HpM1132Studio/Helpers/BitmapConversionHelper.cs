using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media.Imaging;
using SkiaSharp;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace HpM1132Studio.Helpers;

public static class BitmapConversionHelper
{
    public static async Task<SoftwareBitmapSource> ToSoftwareBitmapSourceAsync(SKBitmap skBitmap)
    {
        using var bgra = skBitmap.ColorType == SKColorType.Bgra8888
            ? null
            : skBitmap.Copy(SKColorType.Bgra8888);

        var sourceBmp = bgra ?? skBitmap;
        byte[] bytes = sourceBmp.Bytes;

        var swBitmap = new SoftwareBitmap(
            BitmapPixelFormat.Bgra8,
            sourceBmp.Width,
            sourceBmp.Height,
            BitmapAlphaMode.Premultiplied);

        swBitmap.CopyFromBuffer(bytes.AsBuffer());

        var imgSource = new SoftwareBitmapSource();
        await imgSource.SetBitmapAsync(swBitmap);
        return imgSource;
    }

    public static async Task<BitmapImage> FromFilePathAsync(string path)
    {
        byte[] bytes = await File.ReadAllBytesAsync(path);
        using var ms = new InMemoryRandomAccessStream();
        await ms.WriteAsync(bytes.AsBuffer());
        ms.Seek(0);

        var bmp = new BitmapImage();
        await bmp.SetSourceAsync(ms);
        return bmp;
    }

    public static BitmapImage FromFilePath(string path)
    {
        var bmp = new BitmapImage();
        bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        bmp.UriSource = new Uri(path);
        return bmp;
    }
}
