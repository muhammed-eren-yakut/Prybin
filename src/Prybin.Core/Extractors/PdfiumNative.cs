using System.Reflection;
using System.Runtime.InteropServices;

namespace Prybin.Core.Extractors;

internal static unsafe partial class PdfiumNative
{
    public const int FPDF_ERR_PASSWORD = 4;
    public const int FPDF_PAGEOBJ_IMAGE = 3;
    public const int FPDF_PAGEOBJ_FORM = 5;
    public const int FPDFBitmap_BGRA = 4;
    public const int FPDFBitmap_BGRx = 3;
    public const int FPDFBitmap_BGR = 2;
    public const int FPDFBitmap_Gray = 1;

    private const string LibraryName = "pdfium";

    public static readonly SemaphoreSlim Gate = new(1, 1);
    private static bool _initialized;

    static PdfiumNative()
    {
        NativeLibrary.SetDllImportResolver(typeof(PdfiumNative).Assembly, ResolvePdfiumLibrary);
    }

    private static IntPtr ResolvePdfiumLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!string.Equals(libraryName, LibraryName, StringComparison.OrdinalIgnoreCase))
        {
            return IntPtr.Zero;
        }

        var baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "pdfium.dll"),
            Path.Combine(baseDir, "runtimes", "win-x64", "native", "pdfium.dll"),
            Path.Combine(baseDir, "x64", "pdfium.dll"),
            Path.Combine(baseDir, "pdfium", "x64", "pdfium.dll")
        ];

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out var handle))
            {
                return handle;
            }
        }

        if (NativeLibrary.TryLoad("pdfium.dll", assembly, searchPath, out var defaultHandle))
        {
            return defaultHandle;
        }

        return IntPtr.Zero;
    }

    public static void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        FPDF_InitLibrary();
        _initialized = true;
    }

    public static void Shutdown()
    {
        Gate.Wait();
        try
        {
            if (_initialized)
            {
                FPDF_DestroyLibrary();
                _initialized = false;
            }
        }
        finally
        {
            Gate.Release();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FPDF_IMAGEOBJ_METADATA
    {
        public uint width;
        public uint height;
        public float horizontal_dpi;
        public float vertical_dpi;
        public uint bits_per_pixel;
        public int colorspace;
        public int marked_content_id;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FS_MATRIX
    {
        public float a;
        public float b;
        public float c;
        public float d;
        public float e;
        public float f;
    }

    [LibraryImport(LibraryName)]
    public static partial void FPDF_InitLibrary();

    [LibraryImport(LibraryName)]
    public static partial void FPDF_DestroyLibrary();

    [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
    public static partial IntPtr FPDF_LoadDocument(string file_path, string? password);

    [LibraryImport(LibraryName)]
    public static partial void FPDF_CloseDocument(IntPtr document);

    [LibraryImport(LibraryName)]
    public static partial uint FPDF_GetLastError();

    [LibraryImport(LibraryName)]
    public static partial int FPDF_GetPageCount(IntPtr document);

    [LibraryImport(LibraryName)]
    public static partial IntPtr FPDF_LoadPage(IntPtr document, int page_index);

    [LibraryImport(LibraryName)]
    public static partial void FPDF_ClosePage(IntPtr page);

    [LibraryImport(LibraryName)]
    public static partial int FPDFPage_CountObjects(IntPtr page);

    [LibraryImport(LibraryName)]
    public static partial float FPDF_GetPageWidthF(IntPtr page);

    [LibraryImport(LibraryName)]
    public static partial float FPDF_GetPageHeightF(IntPtr page);

    [LibraryImport(LibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FPDFPageObj_GetBounds(IntPtr page_object, out float left, out float bottom, out float right, out float top);

    [LibraryImport(LibraryName)]
    public static partial IntPtr FPDFPage_GetObject(IntPtr page, int index);

    [LibraryImport(LibraryName)]
    public static partial int FPDFPageObj_GetType(IntPtr page_object);

    [LibraryImport(LibraryName)]
    public static partial int FPDFFormObj_CountObjects(IntPtr form_object);

    [LibraryImport(LibraryName)]
    public static partial IntPtr FPDFFormObj_GetObject(IntPtr form_object, uint index);

    [LibraryImport(LibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FPDFImageObj_GetImageMetadata(IntPtr image_object, IntPtr page, out FPDF_IMAGEOBJ_METADATA metadata);

    [LibraryImport(LibraryName)]
    public static partial int FPDFImageObj_GetImageFilterCount(IntPtr image_object);

    [LibraryImport(LibraryName)]
    public static partial uint FPDFImageObj_GetImageFilter(IntPtr image_object, int index, byte* buffer, uint buflen);

    [LibraryImport(LibraryName)]
    public static partial uint FPDFImageObj_GetImageDataRaw(IntPtr image_object, byte* buffer, uint buflen);

    [LibraryImport(LibraryName)]
    public static partial IntPtr FPDFImageObj_GetBitmap(IntPtr image_object);

    [LibraryImport(LibraryName)]
    public static partial IntPtr FPDFImageObj_GetRenderedBitmap(IntPtr document, IntPtr page, IntPtr image_object);

    [LibraryImport(LibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FPDFPageObj_GetMatrix(IntPtr page_object, out FS_MATRIX matrix);

    [LibraryImport(LibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FPDFPageObj_SetMatrix(IntPtr page_object, in FS_MATRIX matrix);

    [LibraryImport(LibraryName)]
    public static partial int FPDFBitmap_GetWidth(IntPtr bitmap);

    [LibraryImport(LibraryName)]
    public static partial int FPDFBitmap_GetHeight(IntPtr bitmap);

    [LibraryImport(LibraryName)]
    public static partial int FPDFBitmap_GetStride(IntPtr bitmap);

    [LibraryImport(LibraryName)]
    public static partial int FPDFBitmap_GetFormat(IntPtr bitmap);

    [LibraryImport(LibraryName)]
    public static partial IntPtr FPDFBitmap_GetBuffer(IntPtr bitmap);

    [LibraryImport(LibraryName)]
    public static partial void FPDFBitmap_Destroy(IntPtr bitmap);

    [LibraryImport(LibraryName)]
    public static partial int FPDFDoc_GetAttachmentCount(IntPtr document);

    [LibraryImport(LibraryName)]
    public static partial IntPtr FPDFDoc_GetAttachment(IntPtr document, int index);

    [LibraryImport(LibraryName)]
    public static partial uint FPDFAttachment_GetName(IntPtr attachment, char* buffer, uint buflen);

    [LibraryImport(LibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FPDFAttachment_GetFile(IntPtr attachment, byte* buffer, uint buflen, out uint out_buflen);
}
