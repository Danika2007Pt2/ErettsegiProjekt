using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ErettsegiProjekt;

public class DatabaseService
{
    private readonly string _connectionString;

    public DatabaseService(string databasePath)
    {
        _connectionString = $"Data Source={databasePath}";
    }

    public void CreateDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE IF NOT EXISTS Subjects (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                WrittenScore INTEGER NOT NULL,
                HasOralExam INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Topics (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SubjectId INTEGER NOT NULL,
                TopicNumber INTEGER NOT NULL,
                Title TEXT NOT NULL,
                Description TEXT NOT NULL,
                IsLearned INTEGER NOT NULL DEFAULT 0,
                LearnedAt TEXT NULL,
                FOREIGN KEY (SubjectId) REFERENCES Subjects(Id)
            );
            """;
        command.ExecuteNonQuery();
    }

    public void AddSubject(string name, int writtenScore, bool hasOralExam)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Subjects (Name, WrittenScore, HasOralExam)
            VALUES ($name, $writtenScore, $hasOralExam);
            """;
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$writtenScore", writtenScore);
        command.Parameters.AddWithValue("$hasOralExam", hasOralExam ? 1 : 0);
        command.ExecuteNonQuery();
    }

    public void AddTopic(int subjectId, int topicNumber, string title, string description)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Topics (SubjectId, TopicNumber, Title, Description)
            VALUES ($subjectId, $topicNumber, $title, $description);
            """;
        command.Parameters.AddWithValue("$subjectId", subjectId);
        command.Parameters.AddWithValue("$topicNumber", topicNumber);
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$description", description);
        command.ExecuteNonQuery();
    }

    public List<SubjectItem> GetSubjects()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT
                s.Id,
                s.Name,
                s.WrittenScore,
                s.HasOralExam,
                COUNT(t.Id) AS TopicCount
            FROM Subjects s
            LEFT JOIN Topics t ON s.Id = t.SubjectId
            GROUP BY s.Id, s.Name, s.WrittenScore, s.HasOralExam
            ORDER BY s.Name;
            """;

        using var reader = command.ExecuteReader();
        var subjects = new List<SubjectItem>();

        while (reader.Read())
        {
            subjects.Add(new SubjectItem
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                WrittenScore = reader.GetInt32(2),
                HasOralExam = reader.GetBoolean(3),
                TopicCount = reader.GetInt32(4)
            });
        }

        return subjects;
    }

    public List<TopicItem> GetTopics(int? subjectId = null)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT
                t.Id,
                t.SubjectId,
                s.Name,
                t.TopicNumber,
                t.Title,
                t.Description,
                t.IsLearned,
                t.LearnedAt
            FROM Topics t
            INNER JOIN Subjects s ON s.Id = t.SubjectId
            WHERE ($subjectId IS NULL OR t.SubjectId = $subjectId)
            ORDER BY s.Name, t.TopicNumber;
            """;
        command.Parameters.AddWithValue("$subjectId", subjectId is null ? DBNull.Value : subjectId.Value);

        using var reader = command.ExecuteReader();
        var topics = new List<TopicItem>();

        while (reader.Read())
        {
            topics.Add(new TopicItem
            {
                Id = reader.GetInt32(0),
                SubjectId = reader.GetInt32(1),
                SubjectName = reader.GetString(2),
                TopicNumber = reader.GetInt32(3),
                Title = reader.GetString(4),
                Description = reader.GetString(5),
                IsLearned = reader.GetBoolean(6),
                LearnedAt = reader.IsDBNull(7)
                    ? null
                    : DateTime.Parse(reader.GetString(7), CultureInfo.InvariantCulture)
            });
        }

        return topics;
    }

    public void SetTopicLearned(int topicId, bool isLearned)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText =
            """
            UPDATE Topics
            SET IsLearned = $isLearned,
                LearnedAt = $learnedAt
            WHERE Id = $id;
            """;
        command.Parameters.AddWithValue("$id", topicId);
        command.Parameters.AddWithValue("$isLearned", isLearned ? 1 : 0);
        command.Parameters.AddWithValue(
            "$learnedAt",
            isLearned
                ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                : DBNull.Value);
        command.ExecuteNonQuery();
    }

    public List<OralPointNeed> GetOralNeeds(int subjectId)
    {
        var subject = GetSubjects().First(x => x.Id == subjectId);
        if (!subject.HasOralExam)
        {
            return
            [
                new OralPointNeed
                {
                    Grade = "Nincs szóbeli",
                    NeededOralPoints = 0,
                    Note = "Ehhez a tantárgyhoz nincs szóbeli vizsga."
                }
            ];
        }

        var needs = new List<OralPointNeed>();
        var grades = new[]
        {
            new { Name = "2-es", MinPercent = 25 },
            new { Name = "3-as", MinPercent = 40 },
            new { Name = "4-es", MinPercent = 60 },
            new { Name = "5-ös", MinPercent = 80 }
        };

        foreach (var grade in grades)
        {
            var totalNeeded = (int)Math.Ceiling(150 * grade.MinPercent / 100.0);
            var oralNeeded = Math.Max(0, totalNeeded - subject.WrittenScore);

            needs.Add(new OralPointNeed
            {
                Grade = grade.Name,
                NeededOralPoints = oralNeeded,
                Note = oralNeeded > 50 ? "Már nem érhető el." : "Ennyi pont kell a szóbelin."
            });
        }

        return needs;
    }

    public void ExportJson(string filePath)
    {
        var data = new
        {
            Subjects = GetSubjects(),
            Topics = GetTopics()
        };

        var json = JsonSerializer.Serialize(data, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        File.WriteAllText(filePath, json, Encoding.UTF8);
    }

    public void ExportCsv(string filePath)
    {
        var topics = GetTopics();
        var builder = new StringBuilder();
        builder.AppendLine("Tantargy,Tetelszam,Cim,Leiras,Megtanult,MegtanulasDatuma");

        foreach (var topic in topics)
        {
            builder.AppendLine(string.Join(",",
                Escape(topic.SubjectName),
                Escape(topic.TopicNumber.ToString()),
                Escape(topic.Title),
                Escape(topic.Description),
                Escape(topic.IsLearned ? "Igen" : "Nem"),
                Escape(topic.LearnedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "")));
        }

        File.WriteAllText(filePath, builder.ToString(), Encoding.UTF8);
    }

    private static string Escape(string text)
    {
        if (text.Contains('"') || text.Contains(',') || text.Contains('\n'))
        {
            return $"\"{text.Replace("\"", "\"\"")}\"";
        }

        return text;
    }
}
