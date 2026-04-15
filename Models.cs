namespace ErettsegiProjekt;

public class SubjectItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int WrittenScore { get; set; }
    public bool HasOralExam { get; set; }
    public int TopicCount { get; set; }
}

public class TopicItem
{
    public int Id { get; set; }
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = "";
    public int TopicNumber { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsLearned { get; set; }
    public DateTime? LearnedAt { get; set; }
}

public class OralPointNeed
{
    public string Grade { get; set; } = "";
    public int NeededOralPoints { get; set; }
    public string Note { get; set; } = "";
}
