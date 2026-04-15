using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace ErettsegiProjekt;

public partial class MainWindow : Window
{
    private DatabaseService? _database;
    private List<SubjectItem> _subjects = [];
    private List<TopicItem> _topics = [];

    public MainWindow()
    {
        InitializeComponent();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var databasePath = Path.Combine(AppContext.BaseDirectory, "erettsegi.db");
        _database = new DatabaseService(databasePath);
        _database.CreateDatabase();
        RefreshEverything();
    }

    private void RefreshEverything()
    {
        if (_database is null)
        {
            return;
        }

        _subjects = _database.GetSubjects();
        _topics = _database.GetTopics();

        SubjectsDataGrid.ItemsSource = null;
        SubjectsDataGrid.ItemsSource = _subjects;

        SubjectComboBox.ItemsSource = null;
        SubjectComboBox.ItemsSource = _subjects;

        var filterItems = new List<SubjectItem>
        {
            new SubjectItem { Id = 0, Name = "Összes tantárgy" }
        };
        filterItems.AddRange(_subjects);

        FilterSubjectComboBox.ItemsSource = null;
        FilterSubjectComboBox.ItemsSource = filterItems;

        if (SubjectComboBox.SelectedIndex == -1 && SubjectComboBox.Items.Count > 0)
        {
            SubjectComboBox.SelectedIndex = 0;
        }

        if (FilterSubjectComboBox.SelectedIndex == -1 && FilterSubjectComboBox.Items.Count > 0)
        {
            FilterSubjectComboBox.SelectedIndex = 0;
        }

        RefreshOralNeeds();
        RefreshTopicGridAndStats();
    }

    private void SaveSubjectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_database is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(SubjectNameTextBox.Text))
        {
            MessageBox.Show("Add meg a tantárgy nevét.");
            return;
        }

        if (!int.TryParse(WrittenScoreTextBox.Text, out var writtenScore) || writtenScore < 0)
        {
            MessageBox.Show("Az írásbeli pontszám legyen 0 vagy nagyobb.");
            return;
        }

        _database.AddSubject(
            SubjectNameTextBox.Text.Trim(),
            writtenScore,
            HasOralExamCheckBox.IsChecked == true);

        SubjectNameTextBox.Clear();
        WrittenScoreTextBox.Text = "0";
        HasOralExamCheckBox.IsChecked = true;

        RefreshEverything();
        MessageBox.Show("A tantárgy mentése kész.");
    }

    private void SaveTopicButton_Click(object sender, RoutedEventArgs e)
    {
        if (_database is null)
        {
            return;
        }

        if (SubjectComboBox.SelectedValue is not int subjectId)
        {
            MessageBox.Show("Előbb válassz tantárgyat.");
            return;
        }

        if (!int.TryParse(TopicNumberTextBox.Text, out var topicNumber) || topicNumber <= 0)
        {
            MessageBox.Show("A tételszám legyen pozitív egész.");
            return;
        }

        if (string.IsNullOrWhiteSpace(TopicTitleTextBox.Text) || string.IsNullOrWhiteSpace(TopicDescriptionTextBox.Text))
        {
            MessageBox.Show("A cím és a leírás is kötelező.");
            return;
        }

        _database.AddTopic(
            subjectId,
            topicNumber,
            TopicTitleTextBox.Text.Trim(),
            TopicDescriptionTextBox.Text.Trim());

        TopicNumberTextBox.Clear();
        TopicTitleTextBox.Clear();
        TopicDescriptionTextBox.Clear();

        RefreshEverything();
        MessageBox.Show("A tétel mentése kész.");
    }

    private void SubjectComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshOralNeeds();
    }

    private void FilterSubjectComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshTopicGridAndStats();
    }

    private void RefreshOralNeeds()
    {
        if (_database is null || SubjectComboBox.SelectedValue is not int subjectId)
        {
            OralNeedDataGrid.ItemsSource = null;
            return;
        }

        OralNeedDataGrid.ItemsSource = _database.GetOralNeeds(subjectId);
    }

    private void RefreshTopicGridAndStats()
    {
        int? selectedSubjectId = null;

        if (FilterSubjectComboBox.SelectedValue is int value && value > 0)
        {
            selectedSubjectId = value;
        }

        var filteredTopics = selectedSubjectId is null
            ? _topics
            : _topics.Where(x => x.SubjectId == selectedSubjectId.Value).ToList();

        TopicsDataGrid.ItemsSource = null;
        TopicsDataGrid.ItemsSource = filteredTopics;

        var allCount = filteredTopics.Count;
        var learnedCount = filteredTopics.Count(x => x.IsLearned);
        var remainingCount = allCount - learnedCount;

        AllTopicsTextBlock.Text = allCount.ToString();
        LearnedTopicsTextBlock.Text = learnedCount.ToString();
        RemainingTopicsTextBlock.Text = remainingCount.ToString();
    }

    private void LearnedCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_database is null || sender is not CheckBox checkBox || checkBox.Tag is not int topicId)
        {
            return;
        }

        _database.SetTopicLearned(topicId, checkBox.IsChecked == true);
        RefreshEverything();
    }

    private void ExportJsonButton_Click(object sender, RoutedEventArgs e)
    {
        ExportData("json");
    }

    private void ExportCsvButton_Click(object sender, RoutedEventArgs e)
    {
        ExportData("csv");
    }

    private void ExportData(string type)
    {
        if (_database is null)
        {
            return;
        }

        var dialog = new SaveFileDialog();

        if (type == "json")
        {
            dialog.Filter = "JSON fájl (*.json)|*.json";
            dialog.FileName = "erettsegi-export.json";
        }
        else
        {
            dialog.Filter = "CSV fájl (*.csv)|*.csv";
            dialog.FileName = "erettsegi-export.csv";
        }

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        if (type == "json")
        {
            _database.ExportJson(dialog.FileName);
        }
        else
        {
            _database.ExportCsv(dialog.FileName);
        }

        MessageBox.Show("Az export elkészült.");
    }
}