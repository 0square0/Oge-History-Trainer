using History.Models;

namespace History.Services;

public static class AnswerChecker
{
    // Одинаково обрабатываем ключ и ввод ученика.
    public static string Normalize(string text)
    {
        string result = "";
        foreach (char symbol in text.ToUpperInvariant())
        {
            if (!char.IsWhiteSpace(symbol) && symbol != ',' && symbol != '.' && symbol != ';')
                result += symbol;
        }
        return result.Replace('Ё', 'Е');
    }


    public static int Maximum(int number) => number is 1 or 4 or 7 or 13 ? 2 : 1;
    public static readonly int Total = Enumerable.Range(1, 17).Sum(Maximum);

    internal static int Points(int number, string key, string answer)
    {
        key = Normalize(key);
        answer = Normalize(answer);
        if (answer.Length == 0) return 0;
        if (key == answer) return Maximum(number);
        if (Maximum(number) == 1 || !answer.All(char.IsAsciiDigit)) return 0;

        if (number is 4 or 13)
        {
            // Порядок не важен. Повтор цифры не даёт второго совпадения.
            int matched = answer.Intersect(key).Count();
            int errors = Math.Max(key.Length, answer.Length) - matched;
            return Math.Max(0, 2 - errors);
        }

        // № 1 и 7: сравниваем позиции, включая незаполненные.
        if (answer.Length > key.Length) return 0;
        int mistakes = key.Length - answer.Length;
        for (int i = 0; i < answer.Length; i++)
            if (answer[i] != key[i]) mistakes++;
        return mistakes == 1 ? 1 : 0;
    }

    public static TestResult Check(Attempt work)
    {
        var points = work.Questions.Select((q, i) =>
            q.Answers.Max(key => Points(q.Number, key, work.Answers[i]))).ToArray();
        return new TestResult(DateTime.Now, work.Student, work.Questions,
            (string[])work.Answers.Clone(), points, work.Seconds);
    }
}
