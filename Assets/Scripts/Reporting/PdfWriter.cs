using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LeSoCo.Reporting
{
    public enum PdfFontStyle
    {
        Regular,
        Bold,
        Italic
    }

    public readonly struct PdfColor
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;

        public PdfColor(float r, float g, float b)
        {
            R = Clamp01(r);
            G = Clamp01(g);
            B = Clamp01(b);
        }

        public static PdfColor FromHex(int rgbHex)
        {
            float r = ((rgbHex >> 16) & 0xFF) / 255f;
            float g = ((rgbHex >> 8) & 0xFF) / 255f;
            float b = (rgbHex & 0xFF) / 255f;
            return new PdfColor(r, g, b);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        public static readonly PdfColor White = new PdfColor(1f, 1f, 1f);
        public static readonly PdfColor Black = new PdfColor(0.08f, 0.09f, 0.12f);
        public static readonly PdfColor Navy = FromHex(0x0F172A);
        public static readonly PdfColor Slate = FromHex(0x334155);
        public static readonly PdfColor MutedText = FromHex(0x64748B);
        public static readonly PdfColor LightBg = FromHex(0xF8FAFC);
        public static readonly PdfColor CardBorder = FromHex(0xE2E8F0);
        public static readonly PdfColor Blue = FromHex(0x0A84FF);
        public static readonly PdfColor BlueTint = FromHex(0xEFF6FF);
        public static readonly PdfColor Cyan = FromHex(0x0284C7);
        public static readonly PdfColor Green = FromHex(0x16A34A);
        public static readonly PdfColor GreenTint = FromHex(0xF0FDF4);
        public static readonly PdfColor Amber = FromHex(0xD97706);
        public static readonly PdfColor AmberTint = FromHex(0xFFFBEB);
        public static readonly PdfColor Red = FromHex(0xDC2626);
        public static readonly PdfColor RedTint = FromHex(0xFEF2F2);
        public static readonly PdfColor TrackGray = FromHex(0xE2E8F0);
    }

    /// <summary>
    /// Lightweight, zero-dependency pure C# PDF 1.4 writer supporting A4 multi-page layout,
    /// Type1 Helvetica fonts with WinAnsiEncoding, vector shapes (rounded rects, bars, lines),
    /// word-wrapped text, and optional RGB image XObjects.
    /// Coordinates passed to drawing methods use top-down page coordinates (y=0 at top, y=PageHeight at bottom).
    /// </summary>
    public class PdfWriter
    {
        public const float PageWidth = 595f;   // A4 width in points
        public const float PageHeight = 842f;  // A4 height in points
        public const float MarginLeft = 40f;
        public const float MarginRight = 40f;
        public const float MarginTop = 44f;
        public const float MarginBottom = 46f;
        public const float ContentWidth = PageWidth - MarginLeft - MarginRight;

        private sealed class PdfPageContent
        {
            public readonly StringBuilder Stream = new StringBuilder(4096);
            public readonly List<int> ImageObjectIds = new List<int>();
        }

        private sealed class PdfImageXObject
        {
            public string ResourceName;
            public int Width;
            public int Height;
            public byte[] RgbBytes;
            public int ObjectId;
        }

        private readonly List<PdfPageContent> pages = new List<PdfPageContent>();
        private readonly List<PdfImageXObject> images = new List<PdfImageXObject>();
        private int currentPageIndex = -1;

        public float CursorY { get; set; }
        public int PageCount => pages.Count;
        public int CurrentPageNumber => currentPageIndex + 1;

        public Action<PdfWriter, int> OnNewPageHeader { get; set; }

        public PdfWriter()
        {
            AddPage(invokeHeader: false);
        }

        public void AddPage(bool invokeHeader = true)
        {
            pages.Add(new PdfPageContent());
            currentPageIndex = pages.Count - 1;
            CursorY = MarginTop;
            if (invokeHeader && OnNewPageHeader != null)
            {
                OnNewPageHeader(this, CurrentPageNumber);
            }
        }

        public bool EnsureSpace(float requiredHeight)
        {
            if (CursorY + requiredHeight > PageHeight - MarginBottom)
            {
                AddPage(invokeHeader: true);
                return true;
            }
            return false;
        }

        private StringBuilder CurrentStream => pages[currentPageIndex].Stream;

        private static string Fmt(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private float ToPdfY(float topDownY) => PageHeight - topDownY;

        public void SetFillColor(PdfColor color)
        {
            CurrentStream.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} rg\n", color.R, color.G, color.B);
        }

        public void SetStrokeColor(PdfColor color)
        {
            CurrentStream.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} RG\n", color.R, color.G, color.B);
        }

        public void SetLineWidth(float width)
        {
            CurrentStream.AppendFormat(CultureInfo.InvariantCulture, "{0:0.##} w\n", width);
        }

        public void DrawLine(float x1, float y1Top, float x2, float y2Top, PdfColor color, float lineWidth = 0.75f)
        {
            SetStrokeColor(color);
            SetLineWidth(lineWidth);
            CurrentStream.AppendFormat(CultureInfo.InvariantCulture,
                "{0} {1} m {2} {3} l S\n",
                Fmt(x1), Fmt(ToPdfY(y1Top)), Fmt(x2), Fmt(ToPdfY(y2Top)));
        }

        public void FillRect(float x, float yTop, float width, float height, PdfColor fill)
        {
            SetFillColor(fill);
            float pdfY = ToPdfY(yTop + height);
            CurrentStream.AppendFormat(CultureInfo.InvariantCulture,
                "{0} {1} {2} {3} re f\n",
                Fmt(x), Fmt(pdfY), Fmt(width), Fmt(height));
        }

        public void DrawRect(float x, float yTop, float width, float height, PdfColor stroke, float lineWidth = 0.75f)
        {
            SetStrokeColor(stroke);
            SetLineWidth(lineWidth);
            float pdfY = ToPdfY(yTop + height);
            CurrentStream.AppendFormat(CultureInfo.InvariantCulture,
                "{0} {1} {2} {3} re S\n",
                Fmt(x), Fmt(pdfY), Fmt(width), Fmt(height));
        }

        public void FillAndStrokeRoundedRect(float x, float yTop, float width, float height, float radius, PdfColor fill, PdfColor? stroke = null, float lineWidth = 0.75f)
        {
            float r = Math.Min(radius, Math.Min(width, height) * 0.5f);
            if (r <= 0.1f)
            {
                FillRect(x, yTop, width, height, fill);
                if (stroke.HasValue) DrawRect(x, yTop, width, height, stroke.Value, lineWidth);
                return;
            }

            float k = 0.55228475f * r;
            float x0 = x;
            float x1 = x + width;
            float yBot = ToPdfY(yTop + height);
            float yTopPdf = ToPdfY(yTop);

            SetFillColor(fill);
            if (stroke.HasValue)
            {
                SetStrokeColor(stroke.Value);
                SetLineWidth(lineWidth);
            }

            var sb = CurrentStream;
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} m\n", Fmt(x0 + r), Fmt(yBot));
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} l\n", Fmt(x1 - r), Fmt(yBot));
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5} c\n",
                Fmt(x1 - r + k), Fmt(yBot), Fmt(x1), Fmt(yBot + r - k), Fmt(x1), Fmt(yBot + r));
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} l\n", Fmt(x1), Fmt(yTopPdf - r));
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5} c\n",
                Fmt(x1), Fmt(yTopPdf - r + k), Fmt(x1 - r + k), Fmt(yTopPdf), Fmt(x1 - r), Fmt(yTopPdf));
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} l\n", Fmt(x0 + r), Fmt(yTopPdf));
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5} c\n",
                Fmt(x0 + r - k), Fmt(yTopPdf), Fmt(x0), Fmt(yTopPdf - r + k), Fmt(x0), Fmt(yTopPdf - r));
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} l\n", Fmt(x0), Fmt(yBot + r));
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5} c\n",
                Fmt(x0), Fmt(yBot + r - k), Fmt(x0 + r - k), Fmt(yBot), Fmt(x0 + r), Fmt(yBot));
            sb.Append(stroke.HasValue ? "B\n" : "f\n");
        }

        public void DrawText(string text, float x, float yBaselineTopDown, float fontSize, PdfColor color, PdfFontStyle style = PdfFontStyle.Regular)
        {
            if (string.IsNullOrEmpty(text)) return;

            string fontRef = style switch
            {
                PdfFontStyle.Bold => "/F2",
                PdfFontStyle.Italic => "/F3",
                _ => "/F1"
            };

            SetFillColor(color);
            CurrentStream.Append("BT\n");
            CurrentStream.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} Tf\n", fontRef, Fmt(fontSize));
            CurrentStream.AppendFormat(CultureInfo.InvariantCulture, "1 0 0 1 {0} {1} Tm\n", Fmt(x), Fmt(ToPdfY(yBaselineTopDown)));
            CurrentStream.Append(EncodePdfLiteralString(text));
            CurrentStream.Append(" Tj\nET\n");
        }

        public void DrawTextRightAligned(string text, float rightX, float yBaselineTopDown, float fontSize, PdfColor color, PdfFontStyle style = PdfFontStyle.Regular)
        {
            if (string.IsNullOrEmpty(text)) return;
            float width = MeasureTextWidth(text, fontSize, style);
            DrawText(text, rightX - width, yBaselineTopDown, fontSize, color, style);
        }

        public float DrawWrappedText(string text, float x, float yTop, float maxWidth, float fontSize, float lineHeight, PdfColor color, PdfFontStyle style = PdfFontStyle.Regular)
        {
            List<string> lines = WrapText(text, maxWidth, fontSize, style);
            float y = yTop + fontSize * 0.85f;
            for (int i = 0; i < lines.Count; i++)
            {
                DrawText(lines[i], x, y, fontSize, color, style);
                y += lineHeight;
            }
            return lines.Count * lineHeight;
        }

        public static List<string> WrapText(string text, float maxWidth, float fontSize, PdfFontStyle style = PdfFontStyle.Regular)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(text)) return result;

            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] paragraphs = normalized.Split('\n');

            foreach (string para in paragraphs)
            {
                if (string.IsNullOrWhiteSpace(para))
                {
                    result.Add(string.Empty);
                    continue;
                }

                string[] words = para.Split(' ');
                var line = new StringBuilder();

                foreach (string word in words)
                {
                    if (line.Length == 0)
                    {
                        line.Append(word);
                    }
                    else
                    {
                        string candidate = line + " " + word;
                        if (MeasureTextWidth(candidate, fontSize, style) <= maxWidth)
                        {
                            line.Append(' ').Append(word);
                        }
                        else
                        {
                            result.Add(line.ToString());
                            line.Clear();
                            line.Append(word);
                        }
                    }
                }

                if (line.Length > 0)
                {
                    result.Add(line.ToString());
                }
            }

            return result;
        }

        public static float MeasureTextWidth(string text, float fontSize, PdfFontStyle style = PdfFontStyle.Regular)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float units = 0f;
            float boldScale = style == PdfFontStyle.Bold ? 1.06f : 1.0f;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == ' ' || c == 'i' || c == 'l' || c == 'I' || c == '.' || c == ',' || c == ':' || c == ';' || c == '!')
                    units += 0.28f;
                else if (c == 'f' || c == 'j' || c == 'r' || c == 't' || c == '-' || c == '/' || c == '(' || c == ')')
                    units += 0.34f;
                else if (c == 'm' || c == 'w' || c == 'M' || c == 'W' || c == '%' || c == '@')
                    units += 0.80f;
                else if (char.IsUpper(c))
                    units += 0.65f;
                else
                    units += 0.52f;
            }

            return units * fontSize * boldScale;
        }

        public void DrawProgressBar(float x, float yTop, float width, float height, float ratio01, PdfColor fillColor, PdfColor trackColor)
        {
            float clamped = ratio01 < 0f ? 0f : (ratio01 > 1f ? 1f : ratio01);
            float radius = height * 0.5f;
            FillAndStrokeRoundedRect(x, yTop, width, height, radius, trackColor);
            if (clamped > 0.01f)
            {
                float fillW = Math.Max(height, width * clamped);
                fillW = Math.Min(fillW, width);
                FillAndStrokeRoundedRect(x, yTop, fillW, height, radius, fillColor);
            }
        }

        public void DrawBadge(string label, float x, float yTop, float fontSize, PdfColor textColor, PdfColor bgColor, out float badgeWidth)
        {
            float textW = MeasureTextWidth(label, fontSize, PdfFontStyle.Bold);
            float padX = 7f;
            float height = fontSize + 6f;
            badgeWidth = textW + padX * 2f;
            FillAndStrokeRoundedRect(x, yTop, badgeWidth, height, height * 0.5f, bgColor);
            DrawText(label, x + padX, yTop + fontSize + 1.5f, fontSize, textColor, PdfFontStyle.Bold);
        }

        public void DrawRgbImage(byte[] rgbBytes, int pixelWidth, int pixelHeight, float x, float yTop, float drawWidth, float drawHeight)
        {
            if (rgbBytes == null || pixelWidth <= 0 || pixelHeight <= 0) return;
            if (rgbBytes.Length < pixelWidth * pixelHeight * 3) return;

            var img = new PdfImageXObject
            {
                ResourceName = $"/Im{images.Count + 1}",
                Width = pixelWidth,
                Height = pixelHeight,
                RgbBytes = rgbBytes
            };
            images.Add(img);

            float pdfY = ToPdfY(yTop + drawHeight);
            CurrentStream.Append("q\n");
            CurrentStream.AppendFormat(CultureInfo.InvariantCulture,
                "{0} 0 0 {1} {2} {3} cm\n",
                Fmt(drawWidth), Fmt(drawHeight), Fmt(x), Fmt(pdfY));
            CurrentStream.AppendFormat(CultureInfo.InvariantCulture, "{0} Do\nQ\n", img.ResourceName);
        }

        private static string EncodePdfLiteralString(string input)
        {
            var sb = new StringBuilder(input.Length + 4);
            sb.Append('(');
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                switch (c)
                {
                    case '(':
                        sb.Append("\\(");
                        break;
                    case ')':
                        sb.Append("\\)");
                        break;
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    case '\u00B0': // degree symbol in WinAnsi (0xB0 = octal 260)
                        sb.Append("\\260");
                        break;
                    case '\u0394': // Delta
                        sb.Append("Delta");
                        break;
                    case '\u2013': // en-dash
                    case '\u2014': // em-dash
                        sb.Append('-');
                        break;
                    case '\u2018':
                    case '\u2019':
                        sb.Append('\'');
                        break;
                    case '\u201C':
                    case '\u201D':
                        sb.Append('"');
                        break;
                    case '\u2022': // bullet in WinAnsi (0x95 = octal 225)
                        sb.Append("\\225");
                        break;
                    default:
                        if (c >= 32 && c <= 126)
                        {
                            sb.Append(c);
                        }
                        else if (c >= 160 && c <= 255)
                        {
                            sb.Append('\\');
                            sb.Append(Convert.ToString((int)c, 8).PadLeft(3, '0'));
                        }
                        else
                        {
                            sb.Append(' ');
                        }
                        break;
                }
            }
            sb.Append(')');
            return sb.ToString();
        }

        public void WriteToFile(string filePath)
        {
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            byte[] bytes = BuildPdfBytes();
            File.WriteAllBytes(filePath, bytes);
        }

        public byte[] BuildPdfBytes()
        {
            using (var ms = new MemoryStream())
            {
                var offsets = new List<long> { 0 }; // object 0 is always free

                void WriteAscii(string s)
                {
                    byte[] b = Encoding.ASCII.GetBytes(s);
                    ms.Write(b, 0, b.Length);
                }

                // Header
                WriteAscii("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");

                // Object IDs:
                // 1: Catalog
                // 2: Pages
                // 3: Font F1 (Helvetica)
                // 4: Font F2 (Helvetica-Bold)
                // 5: Font F3 (Helvetica-Oblique)
                // 6..(6 + images.Count - 1): Image XObjects
                // Following: pairs of (Page object, Content stream object)
                int nextObjId = 6;
                foreach (var img in images)
                {
                    img.ObjectId = nextObjId++;
                }

                int firstPageObjId = nextObjId;
                var pageObjIds = new List<int>(pages.Count);
                var contentObjIds = new List<int>(pages.Count);
                for (int i = 0; i < pages.Count; i++)
                {
                    pageObjIds.Add(nextObjId++);
                    contentObjIds.Add(nextObjId++);
                }

                int totalObjects = nextObjId - 1;
                while (offsets.Count <= totalObjects) offsets.Add(0);

                // 1: Catalog
                offsets[1] = ms.Position;
                WriteAscii("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

                // 2: Pages
                offsets[2] = ms.Position;
                var kids = new StringBuilder();
                for (int i = 0; i < pageObjIds.Count; i++)
                {
                    if (i > 0) kids.Append(' ');
                    kids.Append(pageObjIds[i]).Append(" 0 R");
                }
                WriteAscii($"2 0 obj\n<< /Type /Pages /Kids [{kids}] /Count {pages.Count} >>\nendobj\n");

                // 3, 4, 5: Fonts
                offsets[3] = ms.Position;
                WriteAscii("3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n");

                offsets[4] = ms.Position;
                WriteAscii("4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>\nendobj\n");

                offsets[5] = ms.Position;
                WriteAscii("5 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Oblique /Encoding /WinAnsiEncoding >>\nendobj\n");

                // Image XObjects
                foreach (var img in images)
                {
                    offsets[img.ObjectId] = ms.Position;
                    WriteAscii($"{img.ObjectId} 0 obj\n<< /Type /XObject /Subtype /Image /Width {img.Width} /Height {img.Height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Length {img.RgbBytes.Length} >>\nstream\n");
                    ms.Write(img.RgbBytes, 0, img.RgbBytes.Length);
                    WriteAscii("\nendstream\nendobj\n");
                }

                // Build shared XObject resource dictionary if images exist
                var xObjDict = new StringBuilder();
                if (images.Count > 0)
                {
                    xObjDict.Append(" /XObject <<");
                    foreach (var img in images)
                    {
                        xObjDict.Append($" {img.ResourceName} {img.ObjectId} 0 R");
                    }
                    xObjDict.Append(" >>");
                }

                // Page & Content objects
                for (int i = 0; i < pages.Count; i++)
                {
                    int pId = pageObjIds[i];
                    int cId = contentObjIds[i];
                    byte[] contentBytes = Encoding.ASCII.GetBytes(pages[i].Stream.ToString());

                    offsets[pId] = ms.Position;
                    WriteAscii($"{pId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Fmt(PageWidth)} {Fmt(PageHeight)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R /F3 5 0 R >>{xObjDict} >> /Contents {cId} 0 R >>\nendobj\n");

                    offsets[cId] = ms.Position;
                    WriteAscii($"{cId} 0 obj\n<< /Length {contentBytes.Length} >>\nstream\n");
                    ms.Write(contentBytes, 0, contentBytes.Length);
                    WriteAscii("\nendstream\nendobj\n");
                }

                // Cross-reference table
                long xrefPos = ms.Position;
                WriteAscii($"xref\n0 {totalObjects + 1}\n");
                WriteAscii("0000000000 65535 f \n");
                for (int id = 1; id <= totalObjects; id++)
                {
                    WriteAscii(offsets[id].ToString("0000000000", CultureInfo.InvariantCulture) + " 00000 n \n");
                }

                // Trailer
                WriteAscii($"trailer\n<< /Size {totalObjects + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");

                return ms.ToArray();
            }
        }
    }
}
