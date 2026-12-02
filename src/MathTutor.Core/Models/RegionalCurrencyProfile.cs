using System;
using System.Globalization;

namespace MathTutor.Core.Models;

/// <summary>
/// Perfil monetario real por país: moneda, símbolo, fracciones, denominaciones
/// circulantes, escalas de precios por nivel y formato de lectura accesible.
/// </summary>
public sealed class RegionalCurrencyProfile
{
    public RegionalContext Region { get; init; }
    public string CurrencyName { get; init; } = "pesos";
    public string CurrencySingularName { get; init; } = "peso";
    public string CurrencySymbol { get; init; } = "$";
    public bool HasFraction { get; init; }
    public string CurrencyFractionName { get; init; } = string.Empty;
    public string ThousandsSeparator { get; init; } = ",";
    public int[] CoinDenominations { get; init; } = Array.Empty<int>();
    public int[] BillDenominations { get; init; } = Array.Empty<int>();
    public int[] PrimaryDenominations => CoinDenominations.Length > 0 ? CoinDenominations : BillDenominations;
    public string PrimaryDenominationSingular => CoinDenominations.Length > 0 ? "moneda" : "billete";
    public string PrimaryDenominationPlural => CoinDenominations.Length > 0 ? "monedas" : "billetes";
    public int EarlyElementaryStep { get; init; } = 1;
    public int UpperElementaryStep { get; init; } = 1;
    public int SecondaryStep { get; init; } = 1;
    public int FoodStep { get; init; } = 1;
    public (int Min, int Max) EarlyElementaryRange { get; init; }
    public (int Min, int Max) UpperElementaryRange { get; init; }
    public (int Min, int Max) SecondaryRange { get; init; }
    public (int Min, int Max) TacoRange { get; init; }
    public (int Min, int Max) DrinkRange { get; init; }

    public string FormatInteger(int amount)
    {
        var nfi = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        nfi.NumberGroupSeparator = ThousandsSeparator;
        nfi.NumberDecimalDigits = 0;
        return amount.ToString("N0", nfi);
    }

    public string FormatAmount(int amount, bool includeCurrencyName = false)
    {
        string formatted = $"{CurrencySymbol}{FormatInteger(amount)}";
        if (!includeCurrencyName)
            return formatted;

        string unit = Math.Abs(amount) == 1 ? CurrencySingularName : CurrencyName;
        return $"{formatted} {unit}";
    }

    public string FormatSpokenAmount(int amount)
    {
        string unit = Math.Abs(amount) == 1 ? CurrencySingularName : CurrencyName;
        return $"{FormatInteger(amount)} {unit}";
    }

    public static RegionalCurrencyProfile For(RegionalContext region) => region switch
    {
        RegionalContext.Colombia => Colombia,
        RegionalContext.Argentina => Argentina,
        RegionalContext.Peru => Peru,
        RegionalContext.Chile => Chile,
        _ => Mexico
    };

    public static RegionalCurrencyProfile Mexico { get; } = new()
    {
        Region = RegionalContext.Mexico,
        CurrencyName = "pesos",
        CurrencySingularName = "peso",
        CurrencySymbol = "$",
        HasFraction = true,
        CurrencyFractionName = "centavos",
        ThousandsSeparator = ",",
        CoinDenominations = new[] { 1, 2, 5, 10, 20 },
        BillDenominations = new[] { 20, 50, 100, 200, 500, 1000 },
        EarlyElementaryStep = 1,
        UpperElementaryStep = 1,
        SecondaryStep = 10,
        FoodStep = 5,
        EarlyElementaryRange = (1, 50),
        UpperElementaryRange = (10, 200),
        SecondaryRange = (100, 2000),
        TacoRange = (25, 45),
        DrinkRange = (20, 35)
    };

    public static RegionalCurrencyProfile Colombia { get; } = new()
    {
        Region = RegionalContext.Colombia,
        CurrencyName = "pesos",
        CurrencySingularName = "peso",
        CurrencySymbol = "$",
        HasFraction = false,
        CurrencyFractionName = string.Empty,
        ThousandsSeparator = ".",
        CoinDenominations = new[] { 50, 100, 200, 500, 1000 },
        BillDenominations = new[] { 1000, 2000, 5000, 10000, 20000, 50000, 100000 },
        EarlyElementaryStep = 100,
        UpperElementaryStep = 500,
        SecondaryStep = 1000,
        FoodStep = 500,
        EarlyElementaryRange = (100, 2000),
        UpperElementaryRange = (1000, 20000),
        SecondaryRange = (5000, 100000),
        TacoRange = (3000, 6000),
        DrinkRange = (2500, 5000)
    };

    public static RegionalCurrencyProfile Chile { get; } = new()
    {
        Region = RegionalContext.Chile,
        CurrencyName = "pesos",
        CurrencySingularName = "peso",
        CurrencySymbol = "$",
        HasFraction = false,
        CurrencyFractionName = string.Empty,
        ThousandsSeparator = ".",
        CoinDenominations = new[] { 10, 50, 100, 500 },
        BillDenominations = new[] { 1000, 2000, 5000, 10000, 20000 },
        EarlyElementaryStep = 50,
        UpperElementaryStep = 500,
        SecondaryStep = 1000,
        FoodStep = 500,
        EarlyElementaryRange = (10, 1000),
        UpperElementaryRange = (500, 20000),
        SecondaryRange = (2000, 100000),
        TacoRange = (2000, 4000),
        DrinkRange = (1500, 3000)
    };

    public static RegionalCurrencyProfile Peru { get; } = new()
    {
        Region = RegionalContext.Peru,
        CurrencyName = "soles",
        CurrencySingularName = "sol",
        CurrencySymbol = "S/",
        HasFraction = true,
        CurrencyFractionName = "céntimos",
        ThousandsSeparator = ",",
        CoinDenominations = new[] { 1, 2, 5 },
        BillDenominations = new[] { 10, 20, 50, 100, 200 },
        EarlyElementaryStep = 1,
        UpperElementaryStep = 1,
        SecondaryStep = 5,
        FoodStep = 1,
        EarlyElementaryRange = (1, 10),
        UpperElementaryRange = (1, 50),
        SecondaryRange = (5, 300),
        TacoRange = (6, 12),
        DrinkRange = (4, 9)
    };

    public static RegionalCurrencyProfile Argentina { get; } = new()
    {
        Region = RegionalContext.Argentina,
        CurrencyName = "pesos",
        CurrencySingularName = "peso",
        CurrencySymbol = "$",
        HasFraction = false,
        CurrencyFractionName = string.Empty,
        ThousandsSeparator = ".",
        CoinDenominations = Array.Empty<int>(),
        BillDenominations = new[] { 100, 200, 500, 1000, 2000, 10000, 20000 },
        EarlyElementaryStep = 100,
        UpperElementaryStep = 500,
        SecondaryStep = 1000,
        FoodStep = 500,
        EarlyElementaryRange = (100, 2000),
        UpperElementaryRange = (500, 20000),
        SecondaryRange = (5000, 200000),
        TacoRange = (1500, 3500),
        DrinkRange = (1500, 3000)
    };
}
