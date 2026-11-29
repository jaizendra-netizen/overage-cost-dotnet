using OneGTMLab.OverageCost;

const string Usage = "usage: overagecost tools.csv [--flag-pct 100]\nCSV columns: tool (label), included_units, base_price, price_per_extra_unit, units_used (your own figures, any currency, any unit, one period). overage cost = max(0, used - included) * price_per_extra_unit. --flag-pct is set by you (default 100): a tool is marked over when units_used is above included_units * flag-pct / 100. More: https://www.onegtmlab.dev/tool-directory/enrichment/hunter";

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.Error.WriteLine(Usage);
    return 2;
}
try
{
    string? path = null;
    decimal flagPct = OverageCost.DefaultFlagPct;
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i] == "--flag-pct")
        {
            if (i + 1 >= args.Length) throw new ArgumentException("--flag-pct needs a number such as 80");
            flagPct = OverageCost.ParseFlagPct(args[++i]);
        }
        else if (args[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException("unknown option " + args[i]);
        else if (path == null) path = args[i];
        else throw new ArgumentException("only one CSV file is allowed");
    }
    if (path == null) throw new ArgumentException("no CSV file given");
    Console.Write(OverageCost.Format(OverageCost.Compute(OverageCost.ParseCsv(File.ReadAllText(path)), flagPct)));
    return 0;
}
catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine("error: " + e.Message);
    return 1;
}
