using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace SatisTakip;

public partial class EndOfDayDialog : Window
{
    public string NoteText { get; private set; } = string.Empty;

    public EndOfDayDialog(int shiftNumber, DateTime startedAt, List<ProductSummaryLine> lines)
    {
        InitializeComponent();

        TxtHeaderTitle.Text = $"Gün Sonu #{shiftNumber} - Kapanış Özeti";
        TxtPeriodInfo.Text = $"Vardiya Açılışı: {startedAt:dd.MM.yyyy HH:mm}   •   Kapanış: {DateTime.Now:dd.MM.yyyy HH:mm}";

        int totalCount = lines.Sum(x => x.SoldCount);
        decimal totalRev = lines.Sum(x => x.TotalRevenue);

        TxtTotalCount.Text = $"{totalCount} adet";
        TxtTotalRevenue.Text = $"{totalRev:N0} ₺";
        ListSummary.ItemsSource = lines;
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void BtnConfirm_Click(object sender, RoutedEventArgs e)
    {
        NoteText = TxtNote.Text?.Trim() ?? string.Empty;
        DialogResult = true;
        Close();
    }
}
