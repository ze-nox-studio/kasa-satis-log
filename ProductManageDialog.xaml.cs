using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SatisTakip;

public class EditableProductRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "İçecek";
    public string PriceText { get; set; } = "0";
    public string AccentHex { get; set; } = "#38BDF8";
}

public partial class ProductManageDialog : Window
{
    private static readonly string[] Palette =
    {
        "#38BDF8", "#A855F7", "#F97316", "#22C55E", "#EF4444", "#F59E0B", "#EC4899", "#14B8A6"
    };

    private readonly ObservableCollection<EditableProductRow> _rows = new();
    public List<DrinkProduct> UpdatedProducts { get; private set; } = new();

    public ProductManageDialog(IEnumerable<DrinkProduct> currentProducts)
    {
        InitializeComponent();

        foreach (var p in currentProducts)
        {
            _rows.Add(new EditableProductRow
            {
                Id = p.Id,
                Name = p.Name,
                Category = p.Category,
                PriceText = p.Price.ToString("0.##", CultureInfo.CurrentCulture),
                AccentHex = p.AccentHex
            });
        }

        ItemsProducts.ItemsSource = _rows;
    }

    private void BtnAddNew_Click(object sender, RoutedEventArgs e)
    {
        string name = TxtNewName.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("Lütfen eklenecek ürünün adını yazın.", "Eksik Bilgi", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParsePrice(TxtNewPrice.Text, out decimal price) || price < 0)
        {
            MessageBox.Show("Lütfen geçerli bir fiyat girin (Örn: 120).", "Geçersiz Fiyat", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string color = Palette[_rows.Count % Palette.Length];
        _rows.Add(new EditableProductRow
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            Name = name,
            Category = string.IsNullOrWhiteSpace(TxtNewCategory.Text) ? "İçecek" : TxtNewCategory.Text.Trim(),
            PriceText = price.ToString("0.##", CultureInfo.CurrentCulture),
            AccentHex = color
        });

        TxtNewName.Clear();
        TxtNewPrice.Clear();
        TxtNewName.Focus();
    }

    private void BtnDeleteRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: EditableProductRow row })
        {
            if (_rows.Count <= 1)
            {
                MessageBox.Show("Listede en az bir ürün bulunmalıdır.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            _rows.Remove(row);
        }
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        var result = new List<DrinkProduct>();
        foreach (var r in _rows)
        {
            string cleanName = r.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(cleanName))
            {
                MessageBox.Show("Ürün adı boş bırakılamaz.", "Hata", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!TryParsePrice(r.PriceText, out decimal price) || price < 0)
            {
                MessageBox.Show($"'{cleanName}' için geçerli bir fiyat girin.", "Hata", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            result.Add(new DrinkProduct
            {
                Id = r.Id,
                Name = cleanName,
                Category = string.IsNullOrWhiteSpace(r.Category) ? "İçecek" : r.Category.Trim(),
                Price = price,
                AccentHex = string.IsNullOrWhiteSpace(r.AccentHex) ? "#38BDF8" : r.AccentHex
            });
        }

        UpdatedProducts = result;
        DialogResult = true;
        Close();
    }

    private static bool TryParsePrice(string? raw, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        string normalized = raw.Trim().Replace("₺", "").Replace("TL", "", StringComparison.OrdinalIgnoreCase).Trim();
        normalized = normalized.Replace(",", ".");
        return decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
    }
}
