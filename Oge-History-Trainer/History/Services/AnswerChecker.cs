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

    public static TestResult Check(Attempt work)
    {
        bool[] correct = new bool[17];
        for (int i = 0; i < work.Questions.Length; i++)
        {
            // Для одного задания может быть несколько допустимых ответов.
            foreach (string key in work.Questions[i].Answers)
            {
                if (Normalize(key) == Normalize(work.Answers[i]))
                {
                    correct[i] = true;
                    break;
                }
            }
        }
        return new TestResult(
            DateTime.Now,
            work.Student,
            work.Questions,
            (string[])work.Answers.Clone(),
            correct,
            work.Seconds
        );
    }
}
