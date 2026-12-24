using System.Numerics;
using System.Text.Json;
using History.Models;

namespace History.Services;

public class TestGenerator
{
    // Ключ — первый номер группы. Например, по ключу 8 хранятся комплекты карт 8, 9, 10.
    private readonly Dictionary<int, List<Question[]>> groups = new();
    private readonly Dictionary<int, Queue<int>> queues = new();
    private readonly HashSet<string> issued = new();
    public BigInteger Count { get; private set; } = 1;

    public TestGenerator(string file)
    {
        string json = File.ReadAllText(file);
        Question[] bank =
            JsonSerializer.Deserialize<Question[]>(json)
            ?? throw new InvalidDataException("Пустой банк заданий.");
        var blocks = new Dictionary<string, List<Question>>();
        var topics = new HashSet<string>();

        foreach (Question q in bank)
        {
            if (
                q.Number < 1
                || q.Number > 17
                || string.IsNullOrWhiteSpace(q.Text)
                || string.IsNullOrWhiteSpace(q.Topic)
                || !topics.Add(q.Topic)
            )
                throw new InvalidDataException(
                    $"Проверьте номер, текст и уникальность Topic у {q.Topic}."
                );
            if (q.Answers == null || q.Answers.Length == 0)
                throw new InvalidDataException($"Нет ключа к {q.Topic}.");
            foreach (string answer in q.Answers)
                if (
                    string.IsNullOrWhiteSpace(answer)
                    || AnswerChecker.Normalize(answer).Length > 32
                )
                    throw new InvalidDataException($"Некорректный ответ к {q.Topic}.");
            if (q.Image != null && !File.Exists($"wwwroot/img/{q.Image}.webp"))
                throw new InvalidDataException($"Не найдено изображение к {q.Topic}.");

            // Отдельный вопрос тоже считаем комплектом, состоящим из одного элемента.
            string key = q.Block == null ? "single:" + q.Topic : "block:" + q.Block;
            if (!blocks.ContainsKey(key))
                blocks[key] = new List<Question>();
            blocks[key].Add(q);
        }

        foreach (List<Question> block in blocks.Values)
        {
            block.Sort((left, right) => left.Number.CompareTo(right.Number));
            int first = block[0].Number;
            // У текущего банка три вида связанных заданий.
            int size = 1;
            if (first == 8 || first == 15)
                size = 3;
            if (first == 13)
                size = 2;
            if (first is 9 or 10 or 14 or 16 or 17 || block.Count != size)
                throw new InvalidDataException($"Неполный комплект {block[0].Topic}.");
            for (int i = 0; i < size; i++)
                if (block[i].Number != first + i || block[i].Material != block[0].Material)
                    throw new InvalidDataException($"Проверьте блок {block[0].Block}.");

            if (!groups.ContainsKey(first))
                groups[first] = new List<Question[]>();
            groups[first].Add(block.ToArray());
        }

        // Для каждого номера или комплекта нужна своя очередь.
        foreach (int first in new int[] { 1, 2, 3, 4, 5, 6, 7, 8, 11, 12, 13, 15 })
        {
            if (!groups.ContainsKey(first))
                throw new InvalidDataException($"Нет заданий №{first}.");
            queues[first] = new Queue<int>();
            Count = checked(Count * groups[first].Count);
        }
    }

    private int Draw(int first)
    {
        Queue<int> queue = queues[first];
        if (queue.Count == 0)
        {
            // Перемешиваем индексы только после того, как выданы все комплекты группы.
            int[] order = new int[groups[first].Count];
            for (int i = 0; i < order.Length; i++)
                order[i] = i;
            Random.Shared.Shuffle(order);
            foreach (int index in order)
                queue.Enqueue(index);
        }
        return queue.Dequeue();
    }

    public Question[]? Next()
    {
        if (Count == 1)
            issued.Clear();
        if (issued.Count >= Count)
            return null;
        var variant = new Question[17];
        var selected = new List<string>();
        foreach (int first in queues.Keys)
        {
            int index = Draw(first);
            Question[] block = groups[first][index];
            selected.Add(block[0].Topic!);
            foreach (Question question in block)
                variant[question.Number - 1] = question;
        }
        // После исчерпания очередей отдельные вопросы могут повторяться.
        // Если совпал весь вариант, берём первый ещё не выданный вариант.
        if (issued.Add(string.Join("|", selected)))
            return variant;
        for (BigInteger code = 0; code < Count; code++)
        {
            BigInteger rest = code;
            selected.Clear();
            foreach (int first in queues.Keys)
            {
                int index = (int)(rest % groups[first].Count);
                rest /= groups[first].Count;
                var replacement = groups[first][index];
                selected.Add(replacement[0].Topic!);
                foreach (Question question in replacement)
                    variant[question.Number - 1] = question;
            }
            if (issued.Add(string.Join("|", selected)))
                return variant;
        }
        return null;
    }
}
