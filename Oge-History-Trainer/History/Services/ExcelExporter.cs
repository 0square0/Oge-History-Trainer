using System.Buffers.Binary;
using System.IO.Compression;
using System.Xml.Linq;
using History.Models;

namespace History.Services;

static class ExcelExporter
{
    static readonly XNamespace X = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly XNamespace P = "http://schemas.openxmlformats.org/package/2006/relationships";
    static readonly XNamespace C = "http://schemas.openxmlformats.org/package/2006/content-types";
    static readonly XNamespace D = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
    static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";

    static XAttribute Attr(XName key, object value) => new(key, value);
    static XElement Rel(int id, string type, string target) =>
        new(P + "Relationship", Attr("Id", "rId" + id), Attr("Type", R.NamespaceName + "/" + type), Attr("Target", target));

    class Sheet(string name, params int[] widths)
    {
        public string Name => name;
        public int Count { get; private set; }
        readonly XElement data = new(X + "sheetData");
        readonly XElement links = new(X + "hyperlinks");

        public void Add(params object[] values)
        {
            Count++;
            data.Add(new XElement(X + "row", Attr("r", Count), values.Select((v, i) =>
                new XElement(X + "c", Attr("r", $"{(char)('A' + i)}{Count}"), Attr("s", Count == 1 ? 1 : 0),
                    v is int ? new XElement(X + "v", v) :
                    new object[]{ Attr("t","inlineStr"), new XElement(X+"is",
                        new XElement(X+"t", Attr(XNamespace.Xml+"space","preserve"),v)) }))));
        }

        public void Style(char col, int style) =>
            data.Elements().Last().Elements().ElementAt(col - 'A').SetAttributeValue("s", style);

        public void Link(char col, Sheet destination, int row)
        {
            links.Add(new XElement(X + "hyperlink", Attr("ref", $"{col}{Count}"),
                Attr("location", $"'{destination.Name}'!A{row}")));
        }

        public XElement Xml(bool filter, bool drawing) => new(X + "worksheet",
            new XElement(X + "sheetViews", new XElement(X + "sheetView", Attr("workbookViewId", 0),
                new XElement(X + "pane", Attr("ySplit", 1), Attr("topLeftCell", "A2"), Attr("activePane", "bottomLeft"), Attr("state", "frozen")))),
            new XElement(X + "cols", widths.Select((w, i) => new XElement(X + "col", Attr("min", i + 1),
                Attr("max", i + 1), Attr("width", w), Attr("customWidth", 1)))), data,
            filter ? new XElement(X + "autoFilter", Attr("ref", $"A1:{(char)('A' + widths.Length - 1)}{Count}")) : null,
            links.HasElements ? links : null,
            drawing ? new XElement(X + "drawing", Attr(R + "id", "rId1")) : null);
    }

    public static byte[] Write(List<TestResult> results)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            void Save(string path, XElement xml)
            {
                using var output = zip.CreateEntry(path).Open();
                xml.Save(output, SaveOptions.DisableFormatting);
            }

            var summary = new Sheet("История", [22, 34, 14, 17, .. Enumerable.Repeat(16, 17), 20]);
            var answers = new Sheet("Ответы учеников", 12, 22, 32, 12, 10, 64, 24, 28, 18, 21);
            var tasks = new Sheet("Задания", 24, 112);
            summary.Add(["Время", "Ученик", "Класс", $"Баллы из {AnswerChecker.Total}", .. Enumerable.Range(1, 17).Select(i => "№ " + i), "Разбор"]);
            answers.Add("Работа", "Время", "Ученик", "Класс", "№", "Вопрос", "Ответ ученика", "Верные ответы", "Результат", "Задание");
            tasks.Add("Задание", "Условие и материалы");
            var drawing = new XElement(D + "wsDr");
            var images = new XElement(P + "Relationships");
            var media = new Dictionary<string, (int Id, int Width, int Height)>();
            var positions = new Dictionary<(int, string, string?, string?, string), int>();
            int picture = 0;

            // У длинного текста Excel может обрезать строку по высоте. Делим материал на части.
            void Paragraph(string label, string text)
            {
                foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
                {
                    for (int i = 0; i < Math.Max(1, line.Length); i += 900)
                    {
                        tasks.Add(label, line.Substring(i, Math.Min(900, line.Length - i)));
                        label = "";
                    }
                }
            }

            int TaskRow(Question q, string correct)
            {
                var key = (q.Number, q.Text, q.Material, q.Image, correct);
                if (positions.TryGetValue(key, out int row)) return row;
                positions[key] = row = tasks.Count + 1;
                tasks.Add("№ " + q.Number, q.Topic ?? "Задание");
                tasks.Style('A', 1);
                tasks.Style('B', 1);
                if (!string.IsNullOrWhiteSpace(q.Material)) Paragraph("Материал", q.Material);
                Paragraph("Вопрос", q.Text);
                if (!string.IsNullOrWhiteSpace(q.Image))
                {
                    var path = Path.Combine("wwwroot", "img", q.Image + ".webp");
                    if (q.Image.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !File.Exists(path))
                        tasks.Add("Иллюстрация", "Файл изображения отсутствует: " + q.Image);
                    else
                    {
                        if (!media.TryGetValue(q.Image, out var item))
                        {
                            using var bitmap = SkiaSharp.SKBitmap.Decode(path);
                            using var png = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
                            var bytes = png.ToArray();
                            int id = media.Count + 1;
                            item = (id, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)),
                                BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)));
                            media.Add(q.Image, item);
                            string file = $"image{id}.png";
                            using var output = zip.CreateEntry("xl/media/" + file, CompressionLevel.NoCompression).Open();
                            output.Write(bytes);
                            images.Add(Rel(id, "image", "../media/" + file));
                        }
                        double scale = Math.Min(1, Math.Min(720d / item.Width, 900d / item.Height));
                        int w = (int)(item.Width * scale), h = (int)(item.Height * scale);
                        drawing.Add(Picture(++picture, item.Id, tasks.Count, w, h));
                        for (int i = 0; i < h + 24; i += 18) tasks.Add(i == 0 ? "Иллюстрация" : "", "");
                    }
                }
                Paragraph("Верные ответы", correct);
                tasks.Add("К результатам", "");
                tasks.Link('A', summary, 1);
                tasks.Style('A', 5);
                return row;
            }

            foreach (var r in results)
            {
                string time = r.Time.ToString("dd.MM.yyyy HH:mm");
                summary.Add([time,r.Student.Name,r.Student.Class,r.Score,
                    ..r.Answers.Select((a,i)=>r.Mark(i)+" "+a),"Посмотреть"]);
                summary.Link('V', answers, answers.Count + 1);
                summary.Style('V', 5);
                for (int i = 0; i < r.Questions.Length; i++)
                {
                    var q = r.Questions[i];
                    string correct = string.Join(" / ", q.Answers);
                    int row = TaskRow(q, correct);
                    bool blank = string.IsNullOrWhiteSpace(r.Answers[i]);
                    int style = blank || (r.Points[i] > 0 && !r.Correct[i]) ? 4 : r.Correct[i] ? 2 : 3;
                    char col = (char)('E' + i);
                    summary.Style(col, style);
                    summary.Link(col, answers, answers.Count + 1);
                    answers.Add(summary.Count - 1, time, r.Student.Name, r.Student.Class, q.Number,
                        q.Text, r.Answers[i], correct, r.Mark(i) + (blank ? " Пропуск" : r.Correct[i] ? " Верно" : r.Points[i] > 0 ? " Частично" : " Ошибка"), "Открыть");
                    answers.Style('I', style);
                    answers.Style('J', 5);
                    answers.Link('J', tasks, row);
                    answers.Link('E', tasks, row);
                    answers.Link('A', summary, summary.Count);
                }
            }

            XElement Part(string file, string type) => new(C + "Override", Attr("PartName", "/xl/" + file),
                Attr("ContentType", "application/vnd.openxmlformats-officedocument." + type + "+xml"));
            XElement Default(string ext, string mime) => new(C + "Default", Attr("Extension", ext), Attr("ContentType", mime));
            var types = new XElement(C + "Types", Default("rels", "application/vnd.openxmlformats-package.relationships+xml"),
                Default("png", "image/png"), Part("workbook.xml", "spreadsheetml.sheet.main"), Part("styles.xml", "spreadsheetml.styles"));
            Save("_rels/.rels", new XElement(P + "Relationships", Rel(1, "officeDocument", "xl/workbook.xml")));
            var sheets = new XElement(X + "sheets");
            var relations = new XElement(P + "Relationships", Rel(4, "styles", "styles.xml"));
            int n = 0;
            foreach (var sheet in new[] { summary, answers, tasks })
            {
                string file = $"worksheets/sheet{++n}.xml";
                sheets.Add(new XElement(X + "sheet", Attr("name", sheet.Name), Attr("sheetId", n), Attr(R + "id", "rId" + n)));
                relations.Add(Rel(n, "worksheet", file));
                types.Add(Part(file, "spreadsheetml.worksheet"));
                Save("xl/" + file, sheet.Xml(n != 3, n == 3 && picture > 0));
            }
            if (picture > 0)
            {
                types.Add(Part("drawings/drawing1.xml", "drawing"));
                Save("xl/worksheets/_rels/sheet3.xml.rels", new XElement(P + "Relationships", Rel(1, "drawing", "../drawings/drawing1.xml")));
                Save("xl/drawings/drawing1.xml", drawing);
                Save("xl/drawings/_rels/drawing1.xml.rels", images);
            }
            Save("[Content_Types].xml", types);
            Save("xl/workbook.xml", new XElement(X + "workbook", sheets));
            Save("xl/_rels/workbook.xml.rels", relations);
            Save("xl/styles.xml", Styles());
        }
        return stream.ToArray();
    }

    static XElement Picture(int id, int media, int row, int width, int height) =>
        new(D + "oneCellAnchor",
            new XElement(D + "from", new XElement(D + "col", 1), new XElement(D + "colOff", 0),
                new XElement(D + "row", row), new XElement(D + "rowOff", 0)),
            new XElement(D + "ext", Attr("cx", width * 9525), Attr("cy", height * 9525)),
            new XElement(D + "pic",
                new XElement(D + "nvPicPr", new XElement(D + "cNvPr", Attr("id", id), Attr("name", "Рисунок " + id)),
                    new XElement(D + "cNvPicPr")),
                new XElement(D + "blipFill", new XElement(A + "blip", Attr(R + "embed", "rId" + media)),
                    new XElement(A + "stretch", new XElement(A + "fillRect"))),
                new XElement(D + "spPr", new XElement(A + "prstGeom", Attr("prst", "rect"), new XElement(A + "avLst")))),
            new XElement(D + "clientData"));

    static XElement Styles()
    {
        XElement Fill(string color) => new(X + "fill", new XElement(X + "patternFill", Attr("patternType", "solid"),
            new XElement(X + "fgColor", Attr("rgb", "FF" + color)), new XElement(X + "bgColor", Attr("indexed", 64))));
        XElement Format(int font, int fill) => new(X + "xf", Attr("fontId", font), Attr("fillId", fill),
            Attr("borderId", 0), Attr("numFmtId", 0), Attr("xfId", 0), Attr("applyAlignment", 1),
            Attr("applyFill", 1), Attr("applyFont", 1), new XElement(X + "alignment", Attr("vertical", "top"), Attr("wrapText", 1)));
        return new XElement(X + "styleSheet",
            new XElement(X + "fonts", Attr("count", 3), new XElement(X + "font", new XElement(X + "sz", Attr("val", 11)), new XElement(X + "name", Attr("val", "Calibri"))),
                new XElement(X + "font", new XElement(X + "b"), new XElement(X + "color", Attr("rgb", "FFFFFFFF"))),
                new XElement(X + "font", new XElement(X + "u"), new XElement(X + "color", Attr("rgb", "FF1559AC")))),
            new XElement(X + "fills", Attr("count", 6),
                new XElement(X + "fill", new XElement(X + "patternFill", Attr("patternType", "none"))),
                new XElement(X + "fill", new XElement(X + "patternFill", Attr("patternType", "gray125"))),
                Fill("18375A"), Fill("D9F3DF"), Fill("FFDDDB"), Fill("FFF1BD")),
            new XElement(X + "borders", Attr("count", 1), new XElement(X + "border")),
            new XElement(X + "cellStyleXfs", Attr("count", 1), new XElement(X + "xf", Attr("fontId", 0), Attr("fillId", 0), Attr("borderId", 0), Attr("numFmtId", 0))),
            new XElement(X + "cellXfs", Attr("count", 6), Format(0, 0), Format(1, 2), Format(0, 3), Format(0, 4), Format(0, 5), Format(2, 0)),
            new XElement(X + "cellStyles", Attr("count", 1), new XElement(X + "cellStyle", Attr("name", "Normal"), Attr("xfId", 0), Attr("builtinId", 0))));
    }
}
