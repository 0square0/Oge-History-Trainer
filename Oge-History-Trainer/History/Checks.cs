using System.IO.Compression;
using History.Services;

// Самопроверка запускается ключом --check. Тестовые работы не попадают в журнал учителя.
static class Checks
{
    public static void Run()
    {
        if (AnswerChecker.Total != 21) throw new Exception("Максимум баллов");
        foreach (var (n, key, answer, expected) in new[]
        {
            (1, "325", "325", 2), (1, "325", "324", 1), (7, "325", "235", 0),
            (7, "325", "32", 1), (7, "325", "", 0), (2, "3241", "5241", 0),
            (4, "12", "21", 2), (4, "12", "13", 1), (4, "12", "123", 1),
            (13, "12", "2", 1), (13, "12", "34", 0), (13, "12", "134", 0),
            (8, "ТРИНАДЦАТЫЙ", "13", 0), (8, "ТРИНАДЦАТЫЙ", "тринадцатый", 1)
        })
            if (AnswerChecker.Points(n, key, answer) != expected)
                throw new Exception($"Ошибка начисления баллов № {n}: {answer}");

        string folder = Directory.CreateTempSubdirectory("oge-check-").FullName;
        try
        {
            var lesson = new Lesson(new TestGenerator("bank.json"), folder);
            var seen = new HashSet<string>();
            for (int pc = 1; pc <= 15; pc++)
            {
                string key = lesson.Start(pc.ToString(), "Ученик " + pc, "9Б");
                var work = lesson.Read(key)!;
                foreach (var q in work.Questions)
                {
                    if (!seen.Add(q.Topic!))
                        throw new Exception("Повтор " + q.Topic);
                    if (q.Image != null && !File.Exists($"wwwroot/img/{q.Image}.webp"))
                        throw new Exception("Нет изображения " + q.Image);
                    if (pc == 1 && q.Number == 4)
                        lesson.Save(key, 4, q.Answers[0][..1]);
                    if (q.Number <= pc)
                        lesson.Save(key, q.Number, q.Answers[0].ToLowerInvariant());
                }
                lesson.Finish(key);
                lesson.Finish(key);
                if (lesson.Read(key)?.Completed?.Score != Enumerable.Range(1, pc).Sum(AnswerChecker.Maximum) + (pc == 1 ? 1 : 0))
                    throw new Exception("Ошибка проверки");
            }
            if (seen.Count != 255 || Directory.GetFiles(folder).Length != 15)
                throw new Exception("Неверное количество заданий или результатов");
            using var book = new ZipArchive(new MemoryStream(lesson.Export()));
            if (book.GetEntry("xl/worksheets/sheet1.xml") == null)
                throw new Exception("Ошибка Excel");
            using var sheet = new StreamReader(book.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            string summary = sheet.ReadToEnd();
            using var details = new StreamReader(book.GetEntry("xl/worksheets/sheet2.xml")!.Open());
            if (!summary.Contains("Баллы из 21") || !summary.Contains("1/2 ") ||
                !details.ReadToEnd().Contains("1/2 Частично"))
                throw new Exception("Шкала Excel");
            Console.WriteLine("Проверены 15 работ, 255 разных заданий и выгрузка Excel.");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
