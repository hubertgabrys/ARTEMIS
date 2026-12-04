using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace USZ_ARTEMIS.Core.Pdf
{
    /// <summary>An RGB colour with components from 0 to 1.</summary>
    public struct PdfColor
    {
        public PdfColor(double red, double green, double blue)
        {
            Red = red;
            Green = green;
            Blue = blue;
        }

        public double Red { get; }

        public double Green { get; }

        public double Blue { get; }

        public static PdfColor FromRgb(byte red, byte green, byte blue) =>
            new PdfColor(red / 255.0, green / 255.0, blue / 255.0);
    }

    /// <summary>
    /// A minimal PDF 1.4 writer for A4 pages with text in the standard Helvetica and Helvetica-Bold
    /// fonts and filled rectangles. It needs no external library and no installed PDF printer. Text is encoded as
    /// WinAnsi (Windows-1252); characters outside it are written as '?'. Coordinates are in points
    /// and measured from the top-left corner of the page.
    /// Ported from USZ_ContourComparison (src/ContourComparison.Core/Export/SimplePdf.cs), which ported it from
    /// USZ_MLC_Calculator (Core/Pdf/SimplePdf.cs). Only the namespace and the PDF producer were changed.
    /// </summary>
    public sealed class SimplePdf
    {
        public const double A4Short = 595.28;
        public const double A4Long = 841.89;

        /// <param name="landscape">A4 landscape instead of portrait.</param>
        public SimplePdf(bool landscape = false)
        {
            PageWidth = landscape ? A4Long : A4Short;
            PageHeight = landscape ? A4Short : A4Long;
        }

        public double PageWidth { get; }

        public double PageHeight { get; }

        // Advance widths in 1/1000 em of Windows-1252 codes 32 to 255 in Helvetica. Taken from Arial,
        // which shares the Helvetica metrics; 0 marks codes that are not defined in Windows-1252.
        private static readonly short[] HelveticaWidths =
        {
            278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
            556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
            1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
            667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
            333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
            556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584, 0,
            556, 0, 222, 556, 333, 1000, 556, 556, 333, 1000, 667, 333, 1000, 0, 611, 0,
            0, 222, 222, 333, 333, 350, 556, 1000, 333, 1000, 500, 333, 944, 0, 500, 667,
            278, 333, 556, 556, 556, 556, 260, 556, 333, 737, 370, 556, 584, 333, 737, 552,
            400, 549, 333, 333, 333, 576, 537, 333, 333, 333, 365, 556, 834, 834, 834, 611,
            667, 667, 667, 667, 667, 667, 1000, 722, 667, 667, 667, 667, 278, 278, 278, 278,
            722, 722, 778, 778, 778, 778, 778, 584, 778, 722, 722, 722, 722, 667, 667, 611,
            556, 556, 556, 556, 556, 556, 889, 500, 556, 556, 556, 556, 278, 278, 278, 278,
            556, 556, 556, 556, 556, 556, 556, 549, 611, 556, 556, 556, 556, 500, 556, 500
        };

        // The same for Helvetica-Bold, taken from Arial Bold.
        private static readonly short[] HelveticaBoldWidths =
        {
            278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278,
            556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611,
            975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778,
            667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556,
            333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611,
            611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584, 0,
            556, 0, 278, 556, 500, 1000, 556, 556, 333, 1000, 667, 333, 1000, 0, 611, 0,
            0, 278, 278, 500, 500, 350, 556, 1000, 333, 1000, 556, 333, 944, 0, 500, 667,
            278, 333, 556, 556, 556, 556, 280, 556, 333, 737, 370, 556, 584, 333, 737, 552,
            400, 549, 333, 333, 333, 576, 556, 333, 333, 333, 365, 556, 834, 834, 834, 611,
            722, 722, 722, 722, 722, 722, 1000, 722, 667, 667, 667, 667, 278, 278, 278, 278,
            722, 722, 778, 778, 778, 778, 778, 584, 778, 722, 722, 722, 722, 667, 667, 611,
            556, 556, 556, 556, 556, 556, 889, 556, 556, 556, 556, 556, 278, 278, 278, 278,
            611, 611, 611, 611, 611, 611, 611, 549, 611, 611, 611, 611, 611, 556, 611, 556
        };

        // Windows-1252 codes 128 to 159 that differ from ISO 8859-1.
        private static readonly Dictionary<char, byte> Windows1252Extras = new Dictionary<char, byte>
        {
            { '€', 0x80 }, { '‚', 0x82 }, { 'ƒ', 0x83 }, { '„', 0x84 },
            { '…', 0x85 }, { '†', 0x86 }, { '‡', 0x87 }, { 'ˆ', 0x88 },
            { '‰', 0x89 }, { 'Š', 0x8A }, { '‹', 0x8B }, { 'Œ', 0x8C },
            { 'Ž', 0x8E }, { '‘', 0x91 }, { '’', 0x92 }, { '“', 0x93 },
            { '”', 0x94 }, { '•', 0x95 }, { '–', 0x96 }, { '—', 0x97 },
            { '˜', 0x98 }, { '™', 0x99 }, { 'š', 0x9A }, { '›', 0x9B },
            { 'œ', 0x9C }, { 'ž', 0x9E }, { 'Ÿ', 0x9F }
        };

        private readonly List<StringBuilder> pages = new List<StringBuilder>();

        public int PageCount => pages.Count;

        /// <summary>Adds an empty page and returns its zero-based index.</summary>
        public int AddPage()
        {
            pages.Add(new StringBuilder());
            return pages.Count - 1;
        }

        /// <summary>Width of <paramref name="text"/> in points at the given font size.</summary>
        public static double TextWidth(string text, double fontSize, bool bold = false)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            short[] widths = bold ? HelveticaBoldWidths : HelveticaWidths;
            int total = 0;
            foreach (char character in text)
                total += widths[Encode(character) - 32];
            return total * fontSize / 1000.0;
        }

        /// <summary>Draws one line of text; <paramref name="baseline"/> is measured from the page top.</summary>
        public void Text(
            int page, double x, double baseline, double fontSize, PdfColor color, string text, bool bold = false)
        {
            if (string.IsNullOrEmpty(text))
                return;

            pages[page]
                .Append(bold ? "BT /F2 " : "BT /F1 ").Append(Number(fontSize)).Append(" Tf ")
                .Append(ColorOperands(color)).Append(" rg ")
                .Append(Number(x)).Append(' ').Append(Number(PageHeight - baseline)).Append(" Td ")
                .Append(LiteralString(text)).Append(" Tj ET\n");
        }

        /// <summary>Fills a rectangle whose top-left corner is (<paramref name="x"/>, <paramref name="top"/>).</summary>
        public void FillRectangle(int page, double x, double top, double width, double height, PdfColor color)
        {
            pages[page]
                .Append(ColorOperands(color)).Append(" rg ")
                .Append(Number(x)).Append(' ').Append(Number(PageHeight - top - height)).Append(' ')
                .Append(Number(width)).Append(' ').Append(Number(height)).Append(" re f\n");
        }

        /// <summary>The complete PDF file.</summary>
        public byte[] ToBytes(string title, DateTime created)
        {
            if (pages.Count == 0)
                AddPage();

            // Every byte written is ASCII, so string positions are byte offsets.
            var file = new StringBuilder();
            var offsets = new List<int>();
            int pageObjectStart = 6;

            file.Append("%PDF-1.4\n");

            BeginObject(file, offsets);
            file.Append("<< /Type /Catalog /Pages 2 0 R >>");
            EndObject(file);

            BeginObject(file, offsets);
            file.Append("<< /Type /Pages /Kids [");
            for (int page = 0; page < pages.Count; page++)
                file.Append(pageObjectStart + 2 * page).Append(" 0 R ");
            file.Append("] /Count ").Append(pages.Count).Append(" >>");
            EndObject(file);

            BeginObject(file, offsets);
            file.Append("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
            EndObject(file);

            BeginObject(file, offsets);
            file.Append("<< /Title ").Append(LiteralString(title ?? ""))
                .Append(" /Producer (USZ_ARTEMIS)")
                .Append(" /CreationDate (D:").Append(created.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture))
                .Append(") >>");
            EndObject(file);

            BeginObject(file, offsets);
            file.Append("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
            EndObject(file);

            for (int page = 0; page < pages.Count; page++)
            {
                int contentObject = pageObjectStart + 2 * page + 1;
                BeginObject(file, offsets);
                file.Append("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ")
                    .Append(Number(PageWidth)).Append(' ').Append(Number(PageHeight))
                    .Append("] /Resources << /Font << /F1 3 0 R /F2 5 0 R >> >> /Contents ")
                    .Append(contentObject).Append(" 0 R >>");
                EndObject(file);

                string content = pages[page].ToString();
                BeginObject(file, offsets);
                file.Append("<< /Length ").Append(content.Length).Append(" >>\nstream\n")
                    .Append(content).Append("\nendstream");
                EndObject(file);
            }

            int xref = file.Length;
            file.Append("xref\n0 ").Append(offsets.Count + 1).Append('\n');
            file.Append("0000000000 65535 f \n");
            foreach (int offset in offsets)
                file.Append(offset.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
            file.Append("trailer\n<< /Size ").Append(offsets.Count + 1)
                .Append(" /Root 1 0 R /Info 4 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");

            return Encoding.ASCII.GetBytes(file.ToString());
        }

        private static void BeginObject(StringBuilder file, List<int> offsets)
        {
            offsets.Add(file.Length);
            file.Append(offsets.Count).Append(" 0 obj\n");
        }

        private static void EndObject(StringBuilder file) => file.Append("\nendobj\n");

        /// <summary>The Windows-1252 code of a character; '?' if it has none.</summary>
        private static byte Encode(char character)
        {
            if ((character >= 32 && character <= 126) || (character >= 160 && character <= 255))
                return (byte)character;

            byte code;
            return Windows1252Extras.TryGetValue(character, out code) ? code : (byte)'?';
        }

        /// <summary>A PDF literal string; non-ASCII codes are written as octal escapes.</summary>
        private static string LiteralString(string text)
        {
            var literal = new StringBuilder("(");
            foreach (char character in text)
            {
                byte code = Encode(character);
                if (code == '(' || code == ')' || code == '\\')
                    literal.Append('\\').Append((char)code);
                else if (code > 126)
                    literal.Append('\\').Append(Convert.ToString(code, 8).PadLeft(3, '0'));
                else
                    literal.Append((char)code);
            }
            return literal.Append(')').ToString();
        }

        private static string ColorOperands(PdfColor color) =>
            Number(color.Red) + " " + Number(color.Green) + " " + Number(color.Blue);

        private static string Number(double value) =>
            Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);
    }
}
