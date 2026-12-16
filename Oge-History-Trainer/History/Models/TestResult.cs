namespace History.Models;

// Структура совместима с журналом предыдущей консольной версии.
public record TestResult(
    DateTime Time,
    Student Student,
    Question[] Questions,
    string[] Answers,
    bool[] Correct,
    int Seconds
)
{
    public int Score => Correct.Count(ok => ok);
}
