using System.Globalization;
using System.Text;

namespace OneGTMLab.OverageCost;

/// <summary>One tool from your CSV. Line is the CSV line number.</summary>
public sealed record ToolRow(string Tool, decimal IncludedUnits, decimal BasePrice, decimal PricePerExtraUnit, decimal UnitsUsed, int Line);

/// <summary>Numbers for one tool. PricePerUsedUnit and UsagePct are null when the divisor is 0.</summary>
public sealed record ToolResult(string Tool, decimal IncludedUnits, decimal UnitsUsed, decimal OverageUnits, decimal OverageCost,
    decimal BasePrice, decimal Total, decimal? PricePerUsedUnit, decimal? UsagePct, bool Over);

/// <summary>The rows (sorted by overage cost, highest first, then tool) and the totals.</summary>
public sealed record Report(IReadOnlyList<ToolResult> Tools, decimal FlagPct, decimal TotalBase, decimal TotalOverage, decimal GrandTotal, int Over);

public static class OverageCost
{
    public const decimal DefaultFlagPct = 100m;

    /// <summary>Split one CSV line. Double quotes may wrap a cell, and "" inside quotes is a quote.</summary>
    public static List<string> SplitLine(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else sb.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }

    static decimal ParseNumber(string raw, string column, int line)
    {
        raw = raw.Trim();
        if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) || v < 0)
            throw new ArgumentException($"row {line}: {column} '{raw}' must be a number of 0 or more");
        return v;
    }

    /// <summary>Parse the CSV text. Columns are found by header name (any order, any case).</summary>
    public static List<ToolRow> ParseCsv(string text)
    {
        var all = text.TrimStart('﻿').Replace("\r", "").Split('\n');
        int headLine = -1;
        for (int i = 0; i < all.Length; i++) if (all[i].Trim().Length > 0) { headLine = i; break; }
        if (headLine < 0) throw new ArgumentException("empty input");
        var head = SplitLine(all[headLine]).Select(h => h.Trim().ToLowerInvariant()).ToList();
        string[] names = { "tool", "included_units", "base_price", "price_per_extra_unit", "units_used" };
        var idx = names.Select(n => head.IndexOf(n)).ToArray();
        var missing = names.Where((n, k) => idx[k] < 0).ToList();
        if (missing.Count > 0) throw new ArgumentException("missing column(s): " + string.Join(", ", missing));
        int need = idx.Max() + 1;
        var rows = new List<ToolRow>();
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = headLine + 1; i < all.Length; i++)
        {
            if (all[i].Trim().Length == 0) continue;
            int line = i + 1;
            var f = SplitLine(all[i]);
            if (f.Count < need) throw new ArgumentException($"row {line}: expected at least {need} cells but found {f.Count}");
            var tool = f[idx[0]].Trim();
            if (tool.Length == 0) throw new ArgumentException($"row {line}: empty tool");
            var included = ParseNumber(f[idx[1]], "included_units", line);
            var basePrice = ParseNumber(f[idx[2]], "base_price", line);
            var extra = ParseNumber(f[idx[3]], "price_per_extra_unit", line);
            var used = ParseNumber(f[idx[4]], "units_used", line);
            if (seen.ContainsKey(tool)) throw new ArgumentException($"duplicate tool '{tool}' (rows {seen[tool]} and {line})");
            seen[tool] = line;
            rows.Add(new ToolRow(tool, included, basePrice, extra, used, line));
        }
        if (rows.Count == 0) throw new ArgumentException("no data rows");
        return rows;
    }

    /// <summary>Parse a --flag-pct value: a decimal of 0 or more.</summary>
    public static decimal ParseFlagPct(string raw)
    {
        if (!decimal.TryParse(raw.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) || v < 0)
            throw new ArgumentException($"--flag-pct '{raw}' must be a number of 0 or more");
        return v;
    }

    static decimal Round(decimal v, int decimals) => Math.Round(v, decimals, MidpointRounding.AwayFromZero);

    /// <summary>
    /// overage_units = max(0, used - included); overage_cost = overage_units * price_per_extra_unit (2 decimals, half up);
    /// total = base_price + overage_cost; price per used unit = total / used (4 decimals); usage = used / included (1 decimal percent).
    /// A tool is "over" when used is above included * flagPct / 100.
    /// </summary>
    public static Report Compute(IReadOnlyList<ToolRow> rows, decimal flagPct = DefaultFlagPct)
    {
        if (flagPct < 0) throw new ArgumentException("--flag-pct must be a number of 0 or more");
        var results = new List<ToolResult>();
        foreach (var r in rows)
        {
            var overUnits = Math.Max(0m, r.UnitsUsed - r.IncludedUnits);
            var overCost = Round(overUnits * r.PricePerExtraUnit, 2);
            var total = Round(r.BasePrice + overCost, 2);
            decimal? perUnit = r.UnitsUsed == 0 ? null : Round(total / r.UnitsUsed, 4);
            decimal? usage = r.IncludedUnits == 0 ? null : Round(r.UnitsUsed / r.IncludedUnits * 100m, 1);
            bool over = r.UnitsUsed > r.IncludedUnits * flagPct / 100m;
            results.Add(new ToolResult(r.Tool, r.IncludedUnits, r.UnitsUsed, overUnits, overCost, r.BasePrice, total, perUnit, usage, over));
        }
        var sorted = results.OrderByDescending(x => x.OverageCost).ThenBy(x => x.Tool, StringComparer.OrdinalIgnoreCase).ToList();
        var totalBase = Round(results.Sum(x => x.BasePrice), 2);
        var totalOver = Round(results.Sum(x => x.OverageCost), 2);
        var grand = Round(results.Sum(x => x.BasePrice) + results.Sum(x => x.OverageCost), 2);
        return new Report(sorted, flagPct, totalBase, totalOver, grand, results.Count(x => x.Over));
    }

    static string Num(decimal v) => v.ToString("0.############################", CultureInfo.InvariantCulture);
    static string Money(decimal v) => v.ToString("F2", CultureInfo.InvariantCulture);

    /// <summary>The report as text: a table, then the totals.</summary>
    public static string Format(Report rep)
    {
        var table = new List<string[]> { new[] { "tool", "included", "used", "usage", "overage_units", "overage_cost", "total", "per_used_unit", "flag" } };
        foreach (var t in rep.Tools)
            table.Add(new[]
            {
                t.Tool, Num(t.IncludedUnits), Num(t.UnitsUsed),
                t.UsagePct is { } u ? u.ToString("F1", CultureInfo.InvariantCulture) + "%" : "n/a",
                Num(t.OverageUnits), Money(t.OverageCost), Money(t.Total),
                t.PricePerUsedUnit is { } p ? p.ToString("F4", CultureInfo.InvariantCulture) : "n/a",
                t.Over ? "over" : ""
            });
        int cols = table[0].Length;
        var width = new int[cols];
        foreach (var r in table) for (int c = 0; c < cols; c++) width[c] = Math.Max(width[c], r[c].Length);
        var sb = new StringBuilder();
        sb.AppendLine($"overage per tool (your figures; \"over\" = used is above included x {Num(rep.FlagPct)}%)");
        foreach (var r in table)
        {
            var line = new StringBuilder();
            for (int c = 0; c < cols; c++)
            {
                if (c > 0) line.Append("  ");
                line.Append(c == 0 || c == cols - 1 ? r[c].PadRight(width[c]) : r[c].PadLeft(width[c]));
            }
            sb.AppendLine(line.ToString().TrimEnd());
        }
        sb.AppendLine();
        sb.AppendLine($"tools: {rep.Tools.Count}");
        sb.AppendLine($"total base: {Money(rep.TotalBase)}");
        sb.AppendLine($"total overage cost: {Money(rep.TotalOverage)}");
        sb.AppendLine($"grand total: {Money(rep.GrandTotal)}");
        sb.AppendLine($"tools flagged over: {rep.Over}");
        return sb.ToString();
    }
}
