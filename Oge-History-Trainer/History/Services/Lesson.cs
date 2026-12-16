using System.Security.Cryptography;
using System.Text.Json;
using History.Models;

namespace History.Services;

public class Lesson
{
    private readonly TestGenerator generator;
    private readonly string folder;
    private readonly Dictionary<string, Attempt> attempts = new();
    private readonly Dictionary<string, int> seats = new();
    private readonly List<TestResult> history = new();

    // Запросы приходят параллельно. Изменяем общие коллекции по очереди.
    private readonly object gate = new();

    public Lesson(TestGenerator generator, string folder)
    {
        this.generator = generator;
        this.folder = folder;
        Directory.CreateDirectory(folder);
        foreach (string file in Directory.GetFiles(folder, "*.json").Order())
        {
            var result = JsonSerializer.Deserialize<TestResult>(File.ReadAllText(file));
            if (result != null)
                history.Add(result);
        }
    }

    public string Start(string device, string name, string grade)
    {
        lock (gate)
        {
            if (!seats.ContainsKey(device))
                seats[device] = seats.Count + 1;
            var student = new Student(name, grade, seats[device]);
            var questions =
                generator.Next() ?? throw new InvalidOperationException("Варианты закончились.");
            string key = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            attempts.Add(key, new Attempt(student, questions));
            return key;
        }
    }

    public Attempt? Read(string key)
    {
        lock (gate)
        {
            if (!attempts.TryGetValue(key, out var work) || work.Expired)
                return null;
            return work.Snapshot();
        }
    }

    // Номер на экране начинается с единицы, индекс массива — с нуля.
    public void Save(string key, int number, string answer)
    {
        lock (gate)
        {
            if (attempts.TryGetValue(key, out var work) && !work.Expired && work.Completed == null)
                work.Answers[number - 1] = answer;
        }
    }

    public bool Finish(string key)
    {
        lock (gate)
        {
            if (!attempts.TryGetValue(key, out var work) || work.Expired)
                return false;
            // Повторная отправка формы не создаёт вторую строку в Excel.
            if (work.Completed != null)
                return true;
            TestResult result = AnswerChecker.Check(work);
            string path = Path.Combine(folder, $"{DateTime.UtcNow.Ticks}-{Guid.NewGuid():N}.json");
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(result));
            File.Move(path + ".tmp", path);
            history.Add(result);
            work.Completed = result;
            return true;
        }
    }

    // В сводке нужна только последняя работа каждого места за текущий запуск.
    public Dictionary<int, Attempt> Summary()
    {
        lock (gate)
        {
            var current = new Dictionary<int, Attempt>();
            foreach (var work in attempts.Values)
            {
                if (work.Expired)
                    continue;
                int pc = work.Student.Pc;
                if (!current.ContainsKey(pc) || current[pc].Start <= work.Start)
                    current[pc] = work.Snapshot();
            }
            return current;
        }
    }

    public byte[] Export()
    {
        lock (gate)
            return ExcelExporter.Write(history);
    }
}
