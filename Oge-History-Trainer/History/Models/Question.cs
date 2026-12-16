namespace History.Models;

// Имена свойств совпадают с полями bank.json. Весь текущий банк использует краткие ответы.
public class Question
{
    public int Number { get; set; }
    public string Text { get; set; } = "";
    public string[] Answers { get; set; } = [];
    public string? Topic { get; set; }
    public string? Image { get; set; }
    public string? Material { get; set; }
    public string? Block { get; set; }
}
