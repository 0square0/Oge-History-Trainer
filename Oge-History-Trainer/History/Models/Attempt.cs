namespace History.Models;

// Черновик хранится на сервере. Страница получает копию массива ответов для показа.
public class Attempt
{
    public Student Student { get; }
    public Question[] Questions { get; }
    public DateTime Start { get; } = DateTime.UtcNow;
    public string[] Answers { get; private set; } = new string[17];
    public TestResult? Completed { get; set; }
    public bool Expired => Completed == null && DateTime.UtcNow >= Start.AddHours(4);
    public int Seconds => Completed?.Seconds ?? (int)(DateTime.UtcNow - Start).TotalSeconds;
    public int Filled => Answers.Count(text => !string.IsNullOrWhiteSpace(text));

    public Attempt(Student student, Question[] questions)
    {
        Student = student;
        Questions = questions;
        Array.Fill(Answers, "");
    }

    public Attempt Snapshot()
    {
        var copy = (Attempt)MemberwiseClone();
        copy.Answers = (string[])Answers.Clone();
        return copy;
    }
}
