using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Azkari;

public partial class ManagerWindow : Window
{
    // bound by the category ComboBox in each grid row (via RelativeSource to this window)
    public string[] Categories { get; } = { "general", "morning", "evening" };

    readonly ObservableCollection<Dhikr> _items;
    readonly Settings _settings;
    readonly Action _onSaved;

    public ManagerWindow(List<Dhikr> azkar, Settings settings, Action onSaved)
    {
        InitializeComponent();
        _settings = settings;
        _onSaved = onSaved;

        // edit on copies so closing without Save discards changes
        _items = new ObservableCollection<Dhikr>(azkar.Select(Clone));
        AzkarGrid.ItemsSource = _items;
        SettingsPanel.DataContext = _settings;
        StartupCheck.IsChecked = Store.IsStartupEnabled();

        AddBtn.Click += (_, _) =>
        {
            var d = new Dhikr { Text = "", Category = "general" };
            _items.Add(d);
            AzkarGrid.SelectedItem = d;
            AzkarGrid.ScrollIntoView(d);
        };
        DelBtn.Click += (_, _) => { if (AzkarGrid.SelectedItem is Dhikr d) _items.Remove(d); };
        SaveBtn.Click += (_, _) => Save();
        CloseBtn.Click += (_, _) => Close();
    }

    static Dhikr Clone(Dhikr d) => new()
    {
        Text = d.Text,
        Translation = d.Translation,
        Category = d.Category,
        Count = d.Count,
        Builtin = d.Builtin,
    };

    void Save()
    {
        // flush the cell the user may still be editing
        AzkarGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        AzkarGrid.CommitEdit(DataGridEditingUnit.Row, true);

        Store.SaveAzkar(_items.Where(d => !string.IsNullOrWhiteSpace(d.Text)));
        Store.SaveSettings(_settings);          // sliders/checkboxes are two-way bound to _settings
        Store.SetStartup(StartupCheck.IsChecked == true);
        _onSaved();
        Status.Text = "تم الحفظ ✓";
    }
}
