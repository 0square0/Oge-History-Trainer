using System.IO.Compression;
using System.Xml.Linq;
using History.Models;

namespace History.Services;

// Формируем XLSX в памяти. Это ZIP-архив с XML-документами книги и листа.
static class ExcelExporter
{
    public static byte[] Write(List<TestResult> results)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            // Каждая XML-часть записывается отдельным файлом внутри архива.
            void Add(string name, XElement xml)
            {
                using var file = zip.CreateEntry(name).Open();
                xml.Save(file);
            }

            // Пространства имён определяют типы содержимого, связи между файлами и структуру таблицы.
            XNamespace ct = "http://schemas.openxmlformats.org/package/2006/content-types";
            XNamespace rel = "http://schemas.openxmlformats.org/package/2006/relationships";
            XNamespace doc = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            XNamespace x = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XElement Link(string type, string path) =>
                new(
                    rel + "Relationships",
                    new XElement(
                        rel + "Relationship",
                        new XAttribute("Id", "rId1"),
                        new XAttribute("Type", doc.NamespaceName + "/" + type),
                        new XAttribute("Target", path)
                    )
                );
            XElement Part(string name, string type) =>
                new(
                    ct + "Override",
                    new XAttribute("PartName", "/xl/" + name),
                    new XAttribute(
                        "ContentType",
                        "application/vnd.openxmlformats-officedocument.spreadsheetml."
                            + type
                            + "+xml"
                    )
                );

            // Описываем книгу с одним листом и связываем её части по идентификатору rId1.
            Add(
                "[Content_Types].xml",
                new XElement(
                    ct + "Types",
                    new XElement(
                        ct + "Default",
                        new XAttribute("Extension", "rels"),
                        new XAttribute(
                            "ContentType",
                            "application/vnd.openxmlformats-package.relationships+xml"
                        )
                    ),
                    Part("workbook.xml", "sheet.main"),
                    Part("worksheets/sheet1.xml", "worksheet")
                )
            );
            Add("_rels/.rels", Link("officeDocument", "xl/workbook.xml"));
            Add("xl/_rels/workbook.xml.rels", Link("worksheet", "worksheets/sheet1.xml"));
            Add(
                "xl/workbook.xml",
                new XElement(
                    x + "workbook",
                    new XElement(
                        x + "sheets",
                        new XElement(
                            x + "sheet",
                            new XAttribute("name", "История"),
                            new XAttribute("sheetId", 1),
                            new XAttribute(doc + "id", "rId1")
                        )
                    )
                )
            );

            // Баллы записываем числами, а введённые учениками значения — текстом, чтобы сохранить начальные нули.
            XElement Row(IEnumerable<object> cells) =>
                new(
                    x + "row",
                    cells.Select(v =>
                        v is int
                            ? new XElement(x + "c", new XElement(x + "v", v))
                            : new XElement(
                                x + "c",
                                new XAttribute("t", "inlineStr"),
                                new XElement(x + "is", new XElement(x + "t", v))
                            )
                    )
                );

            // Одна строка на попытку. За четырьмя общими столбцами следуют ответы по номерам 1–17.
            var rows = new XElement(
                x + "sheetData",
                Row(
                    new[] { "Время", "Ученик", "Класс", "Верно из 17" }.Concat(
                        Enumerable.Range(1, 17).Select(i => "№ " + i)
                    )
                )
            );
            foreach (var r in results)
                rows.Add(
                    Row(
                        new object[]
                        {
                            r.Time.ToString("dd.MM.yyyy HH:mm"),
                            r.Student.Name,
                            r.Student.Class,
                            r.Score,
                        }.Concat(r.Answers.Select((a, i) => (r.Correct[i] ? "+ " : "− ") + a))
                    )
                );
            XElement Col(int i, int j, int w) =>
                new(
                    x + "col",
                    new XAttribute("min", i),
                    new XAttribute("max", j),
                    new XAttribute("width", w),
                    new XAttribute("customWidth", 1)
                );
            Add(
                "xl/worksheets/sheet1.xml",
                new XElement(
                    x + "worksheet",
                    new XElement(x + "cols", Col(1, 1, 22), Col(2, 2, 34), Col(3, 21, 17)),
                    rows
                )
            );
        }
        return stream.ToArray();
    }
}
