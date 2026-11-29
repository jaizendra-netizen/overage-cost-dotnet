using System.Diagnostics;
using OneGTMLab.OverageCost;
var fail = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "ok   " : "FAIL ") + name); if (!ok) fail++; }
static bool Throws(Action a, string? contains = null) { try { a(); return false; } catch (ArgumentException e) { return contains == null || e.Message.Contains(contains); } }

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
var rows = OverageCost.ParseCsv(File.ReadAllText(Path.Combine(root, "sample.csv")));
Check("6 rows read", rows.Count == 6 && rows[0].Tool == "Tool A" && rows[5].Tool == "Tool F");

// Hand arithmetic (sample, --flag-pct 70).
// A: 1200 - 1000 = 200 over x 0.05 = 10.00; total 49 + 10 = 59.00; 59 / 1200 = 0.049166 -> 0.0492; usage 120.0%.
// B: 3500 < 5000 so 0 over; total 99.00; 99 / 3500 = 0.028285 -> 0.0283; usage 70.0%.
// C: 380 - 200 = 180 x 0.5 = 90.00; total 20 + 90 = 110.00; 110 / 380 = 0.289473 -> 0.2895; usage 190.0%.
// D: included 0, 50 used x 0.1 = 5.00; total 5.00; 5 / 50 = 0.1000; usage n/a.
// E: used 0, total 10.00; per used unit n/a; usage 0.0%.
// F: 300 < 400 so 0 over; total 30.00; 30 / 300 = 0.1000; usage 75.0%.
const string H = "tool,included_units,base_price,price_per_extra_unit,units_used\n";
var rep = OverageCost.Compute(rows, 70m);
ToolResult T(string n) => rep.Tools.First(t => t.Tool == n);
Check("Tool A: 200 over units, 10.00, total 59.00, 0.0492, 120.0%", T("Tool A") is { OverageUnits: 200m, OverageCost: 10m, Total: 59m, PricePerUsedUnit: 0.0492m, UsagePct: 120.0m });
Check("Tool B: no overage, total 99.00, 0.0283, 70.0%", T("Tool B") is { OverageUnits: 0m, OverageCost: 0m, Total: 99m, PricePerUsedUnit: 0.0283m, UsagePct: 70.0m });
Check("Tool C: 180 over units, 90.00, total 110.00, 0.2895, 190.0%", T("Tool C") is { OverageUnits: 180m, OverageCost: 90m, Total: 110m, PricePerUsedUnit: 0.2895m, UsagePct: 190.0m });
Check("Tool D: included 0 gives usage n/a, 5.00 overage, 0.1000", T("Tool D") is { OverageCost: 5m, Total: 5m, PricePerUsedUnit: 0.1000m, UsagePct: null });
Check("Tool E: used 0 gives price per used unit n/a, usage 0.0%", T("Tool E") is { Total: 10m, PricePerUsedUnit: null, UsagePct: 0.0m });
Check("Tool F: 30.00, 0.1000, 75.0%", T("Tool F") is { OverageCost: 0m, Total: 30m, PricePerUsedUnit: 0.1000m, UsagePct: 75.0m });
Check("sorted by overage cost desc then tool: C, A, D, B, E, F", rep.Tools.Select(t => t.Tool).SequenceEqual(new[] { "Tool C", "Tool A", "Tool D", "Tool B", "Tool E", "Tool F" }));
Check("totals: base 208.00, overage 105.00, grand 313.00", rep.TotalBase == 208m && rep.TotalOverage == 105m && rep.GrandTotal == 313m);
// Flag at 70: A 1200 > 700, B 3500 > 3500 is false (equal is not above), C 380 > 140, D 50 > 0, E 0 > 70 false, F 300 > 280. Four over.
Check("flag 70: over = A, C, D, F (B is equal, not above)", rep.Over == 4 && T("Tool A").Over && T("Tool C").Over && T("Tool D").Over && T("Tool F").Over && !T("Tool B").Over && !T("Tool E").Over);
var def = OverageCost.Compute(rows);
Check("default flag 100: over = A, C, D (F is under its included amount)", def.Over == 3 && def.FlagPct == 100m && def.Tools.Where(t => t.Over).Select(t => t.Tool).OrderBy(x => x).SequenceEqual(new[] { "Tool A", "Tool C", "Tool D" }));
Check("flag 0: any used above 0 is over (A, B, C, D, F)", OverageCost.Compute(rows, 0m).Over == 5);
var text = OverageCost.Format(rep);
Check("format has the rows and the totals", text.Contains("Tool C       200   380  190.0%            180         90.00  110.00         0.2895  over") && text.Contains("total base: 208.00") && text.Contains("total overage cost: 105.00") && text.Contains("grand total: 313.00") && text.Contains("tools flagged over: 4") && text.Contains("tools: 6"));
Check("rounding: 3 over units x 0.005 = 0.015 becomes 0.02 (half up)", OverageCost.Compute(OverageCost.ParseCsv(H + "r,0,0,0.005,3\n")).Tools[0].OverageCost == 0.02m);
Check("columns in any order, quoted tool name with a comma", OverageCost.ParseCsv("units_used,price_per_extra_unit,base_price,included_units,TOOL\n1,1,1,1,\"A, big\"\n")[0].Tool == "A, big");
Check("decimal units work: 2.5 used, 1.5 included, 0.2 each = 0.20", OverageCost.Compute(OverageCost.ParseCsv(H + "d,1.5,1,0.2,2.5\n")).Tools[0].OverageCost == 0.20m);

// Errors.
Check("bad number names the row", Throws(() => OverageCost.ParseCsv(H + "a,1,1,1,1\nb,x,1,1,1\n"), "row 3"));
Check("negative number refused", Throws(() => OverageCost.ParseCsv(H + "a,1,-1,1,1\n"), "base_price"));
Check("empty tool names the row", Throws(() => OverageCost.ParseCsv(H + ",1,1,1,1\n"), "row 2"));
Check("duplicate tool names the label", Throws(() => OverageCost.ParseCsv(H + "Alpha,1,1,1,1\nalpha,2,2,2,2\n"), "duplicate tool 'alpha'"));
Check("missing column", Throws(() => OverageCost.ParseCsv("tool,included_units\na,1\n"), "units_used"));
Check("no rows", Throws(() => OverageCost.ParseCsv(H), "no data rows"));
Check("empty input", Throws(() => OverageCost.ParseCsv("")));
Check("bad --flag-pct text", Throws(() => OverageCost.ParseFlagPct("abc"), "--flag-pct"));
Check("negative --flag-pct", Throws(() => OverageCost.ParseFlagPct("-5"), "--flag-pct"));
Check("negative flag in Compute", Throws(() => OverageCost.Compute(rows, -1m), "--flag-pct"));

// Command line.
var dll = Path.Combine(AppContext.BaseDirectory, "OneGTMLab.OverageCost.dll");
(int code, string err, string outp) Run(params string[] a)
{
    var psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet") { RedirectStandardError = true, RedirectStandardOutput = true };
    psi.ArgumentList.Add(dll);
    foreach (var x in a) psi.ArgumentList.Add(x);
    using var p = Process.Start(psi)!;
    var o = p.StandardOutput.ReadToEnd(); var e = p.StandardError.ReadToEnd();
    p.WaitForExit();
    return (p.ExitCode, e, o);
}
var sample = Path.Combine(root, "sample.csv");
var miss = Run(Path.Combine(root, "does-not-exist.csv"));
Check("CLI: missing file exits non-zero with an error message", miss.code != 0 && miss.err.StartsWith("error:"));
var badPct = Run(sample, "--flag-pct", "-5");
Check("CLI: bad --flag-pct exits non-zero", badPct.code != 0 && badPct.err.Contains("--flag-pct"));
var opt = Run(sample, "--nope");
Check("CLI: unknown option exits non-zero", opt.code != 0 && opt.err.Contains("unknown option"));
var good = Run(sample, "--flag-pct", "70");
Check("CLI: sample runs with exit 0", good.code == 0 && good.outp.Contains("grand total: 313.00") && good.outp.Contains("tools flagged over: 4"));
return fail;
