using History.Services;

namespace History.Models;

public record TestResult(
    DateTime Time,
    Student Student,
    Question[] Questions,
    string[] Answers,
    int[] Points,
    int Seconds
)
{
    public int Score => Points.Sum();
    public bool[] Correct { get; } = Points.Select((p, i) =>
        p == AnswerChecker.Maximum(Questions[i].Number)).ToArray();
    public int Incomplete => Correct.Count(ok => !ok);
    public string Mark(int i) => $"{Points[i]}/{AnswerChecker.Maximum(Questions[i].Number)}";
}
