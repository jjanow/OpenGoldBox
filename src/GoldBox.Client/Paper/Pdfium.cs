using System.Runtime.InteropServices;

namespace GoldBox.Client.Paper;

/// <summary>
/// The few PDFium calls the journal reader needs (docs/journal.md "The entry from the PDF"). The library is the
/// bblanchon.PDFium package's, one file for the platform beside the program (GoldBox.Client.csproj). PDFium is not
/// thread-safe: every call is made under <see cref="Lock"/>.
/// </summary>
internal static partial class Pdfium
{
    private const string Lib = "pdfium";

    /// <summary>Held around every call.</summary>
    public static readonly Lock Lock = new();

    private static bool _ready;

    /// <summary>Starts the library once (under <see cref="Lock"/>). Throws <see cref="DllNotFoundException"/> when it is missing.</summary>
    public static void Start()
    {
        if (_ready)
            return;
        FPDF_InitLibrary();
        _ready = true;
    }

    public const int ErrorPassword = 4, ErrorSecurity = 5;

    /// <summary>FPDFBitmap_BGRx, and the flag that writes it as RGBx.</summary>
    public const int BitmapBgrx = 3, ReverseByteOrder = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    public struct SizeF
    {
        public float Width, Height;
    }

    [LibraryImport(Lib)]
    private static partial void FPDF_InitLibrary();

    [LibraryImport(Lib)]
    public static partial nint FPDF_LoadMemDocument64(nint data, nuint size, nint password);

    /// <summary>C's <c>unsigned long</c>: 32 bits on Windows, 64 elsewhere; the codes fit either.</summary>
    [LibraryImport(Lib)]
    public static partial CULong FPDF_GetLastError();

    [LibraryImport(Lib)]
    public static partial void FPDF_CloseDocument(nint document);

    [LibraryImport(Lib)]
    public static partial int FPDF_GetPageCount(nint document);

    [LibraryImport(Lib)]
    public static partial int FPDF_GetPageSizeByIndexF(nint document, int page, out SizeF size);

    [LibraryImport(Lib)]
    public static partial nint FPDF_LoadPage(nint document, int page);

    [LibraryImport(Lib)]
    public static partial void FPDF_ClosePage(nint page);

    [LibraryImport(Lib)]
    public static partial nint FPDFBitmap_CreateEx(int width, int height, int format, nint scan0, int stride);

    [LibraryImport(Lib)]
    public static partial void FPDFBitmap_Destroy(nint bitmap);

    [LibraryImport(Lib)]
    public static partial void FPDF_RenderPageBitmap(nint bitmap, nint page, int startX, int startY, int sizeX, int sizeY, int rotate, int flags);

    [LibraryImport(Lib)]
    public static partial nint FPDFText_LoadPage(nint page);

    [LibraryImport(Lib)]
    public static partial void FPDFText_ClosePage(nint text);

    [LibraryImport(Lib)]
    public static partial int FPDFText_CountChars(nint text);

    [LibraryImport(Lib)]
    public static partial uint FPDFText_GetUnicode(nint text, int index);
}
