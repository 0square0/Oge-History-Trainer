using System.IO.Compression;
using History.Services;

// Самопроверка запускается ключом --check. Тестовые работы не попадают в журнал учителя.
static class Checks
{
    public static void Run()
    {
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
                    if (q.Image != null && !File.Exists($"wwwroot/img/{q.Image}.png"))
                        throw new Exception("Нет изображения " + q.Image);
                    if (q.Number <= pc)
                        lesson.Save(key, q.Number, q.Answers[0].ToLowerInvariant());
                }
                lesson.Finish(key);
                lesson.Finish(key);
                if (lesson.Read(key)?.Completed?.Score != pc)
                    throw new Exception("Ошибка проверки");
            }
            if (seen.Count != 255 || Directory.GetFiles(folder).Length != 15)
                throw new Exception("Неверное количество заданий или результатов");
            using var book = new ZipArchive(new MemoryStream(lesson.Export()));
            if (book.GetEntry("xl/worksheets/sheet1.xml") == null)
                throw new Exception("Ошибка Excel");
            Console.WriteLine("Проверены 15 работ, 255 разных заданий и выгрузка Excel.");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
