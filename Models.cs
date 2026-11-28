using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace SatisTakip;

public class DrinkProduct : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private decimal _price;
    private string _accentHex = "#38BDF8";
    private string _category = "İçecek";
    private int _currentSoldCount;
    private decimal _currentRevenue;

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];

    public string Name
    {
        get => _name;
        set { _name = value; OnPropertyChanged(); }
    }

    public decimal Price
    {
        get => _price;
        set { _price = value; OnPropertyChanged(); OnPropertyChanged(nameof(PriceFormatted)); }
    }

    public string AccentHex
    {
        get => _accentHex;
        set { _accentHex = value; OnPropertyChanged(); OnPropertyChanged(nameof(AccentBrush)); }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public Brush AccentBrush
    {
        get
        {
            try
            {
                var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(_accentHex)!;
                if (brush.CanFreeze) brush.Freeze();
                return brush;
            }
            catch
            {
                return Brushes.DeepSkyBlue;
            }
        }
    }

    public string Category
    {
        get => _category;
        set { _category = value; OnPropertyChanged(); }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public int CurrentSoldCount
    {
        get => _currentSoldCount;
        set
        {
            _currentSoldCount = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SoldBadgeText));
            OnPropertyChanged(nameof(CanDecrement));
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public decimal CurrentRevenue
    {
        get => _currentRevenue;
        set
        {
            _currentRevenue = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(RevenueFormatted));
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public string PriceFormatted => $"{Price:N0} ₺";

    [System.Text.Json.Serialization.JsonIgnore]
    public string SoldBadgeText => $"{CurrentSoldCount} adet";

    [System.Text.Json.Serialization.JsonIgnore]
    public string RevenueFormatted => $"{CurrentRevenue:N0} ₺";

    [System.Text.Json.Serialization.JsonIgnore]
    public bool CanDecrement => CurrentSoldCount > 0;

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
}

public class SaleTransaction
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string ProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int QuantityDelta { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalAmount { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsCancellation => QuantityDelta < 0;

    [System.Text.Json.Serialization.JsonIgnore]
    public string TimeText => Timestamp.ToString("HH:mm:ss");

    [System.Text.Json.Serialization.JsonIgnore]
    public string FullDateTimeText => Timestamp.ToString("dd.MM.yyyy HH:mm:ss");

    [System.Text.Json.Serialization.JsonIgnore]
    public string ActionSummary => QuantityDelta > 0
        ? $"+{QuantityDelta}x {ProductName}"
        : $"{QuantityDelta}x {ProductName} (İptal)";

    [System.Text.Json.Serialization.JsonIgnore]
    public string AmountFormatted => QuantityDelta > 0
        ? $"+{TotalAmount:N0} ₺"
        : $"{TotalAmount:N0} ₺";

    [System.Text.Json.Serialization.JsonIgnore]
    public Brush AmountBrush => QuantityDelta > 0
        ? new SolidColorBrush(Color.FromRgb(16, 185, 129))
        : new SolidColorBrush(Color.FromRgb(248, 113, 113));
}

public class ActiveShiftState
{
    public int ShiftNumber { get; set; } = 1;
    public DateTime StartedAt { get; set; } = DateTime.Now;
    public List<SaleTransaction> Transactions { get; set; } = new();
}

public class ProductSummaryLine
{
    public string ProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public decimal UnitPriceSnapshot { get; set; }
    public int SoldCount { get; set; }
    public decimal TotalRevenue { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public string SoldCountText => $"{SoldCount} adet";

    [System.Text.Json.Serialization.JsonIgnore]
    public string UnitPriceText => $"{UnitPriceSnapshot:N0} ₺";

    [System.Text.Json.Serialization.JsonIgnore]
    public string RevenueText => $"{TotalRevenue:N0} ₺";
}

public class EndOfDayReport
{
    public int ReportNumber { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime ClosedAt { get; set; }
    public string Note { get; set; } = string.Empty;
    public int TotalItemsSold { get; set; }
    public decimal GrandTotalRevenue { get; set; }
    public string ReportFilePath { get; set; } = string.Empty;
    public List<ProductSummaryLine> ProductSummaries { get; set; } = new();
    public List<SaleTransaction> Transactions { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public string TitleText => $"Gün Sonu #{ReportNumber}  •  {ClosedAt:dd.MM.yyyy HH:mm}";

    [System.Text.Json.Serialization.JsonIgnore]
    public string PeriodText => $"{StartedAt:dd.MM.yyyy HH:mm}  ->  {ClosedAt:dd.MM.yyyy HH:mm}";

    [System.Text.Json.Serialization.JsonIgnore]
    public string TotalRevenueText => $"{GrandTotalRevenue:N0} ₺";

    [System.Text.Json.Serialization.JsonIgnore]
    public string TotalItemsText => $"{TotalItemsSold} adet";
}
