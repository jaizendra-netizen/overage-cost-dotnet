# OneGTMLab.OverageCost

.NET library and command line tool (overagecost). Give it a CSV with your own plan figures for several tools (the units included, the plan price for the period, the price per extra unit and the units used) and it works out, per tool, the units above the included amount, the overage charge, the total, the effective price per used unit and how much of the included amount was used. It multiplies the figures you give and reads no vendor data; the period and the unit are whatever you use consistently, and any currency works. Per tool: overage_units = max(0, units_used - included_units); overage_cost = overage_units * price_per_extra_unit, rounded to 2 decimals (half up); total = base_price + overage_cost; price per used unit = total / units_used with 4 decimals (n/a when nothing was used); usage = units_used / included_units as a percentage with 1 decimal (n/a when nothing is included). A tool is marked "over" when units_used is above included_units * --flag-pct / 100 (with nothing included, any use above 0 is over); an equal value is not above. --flag-pct is a number set by you (0 or more, default 100). The table is sorted by overage cost, highest first, then by tool name, and the totals give the number of tools, the total base, the total overage cost, the grand total and the number of tools marked over. Figures with more than 2 decimals can make a printed row differ by a cent from the sum of the printed parts. A bad number (the row is named), a duplicate tool (the tool is named), a bad --flag-pct, missing columns, a missing file, no rows or an unknown option stops the run with an error and a non-zero exit code.

Part of the [OneGTMLab](https://www.onegtmlab.dev) free GTM tools. Background on the idea: [Hunter](https://www.onegtmlab.dev/tool-directory/enrichment/hunter).

## Install

```
dotnet tool install --global OneGTMLab.OverageCost
# or as a library: dotnet add package OneGTMLab.OverageCost
```

## Use

CSV columns: tool (label), included_units (0 or more), base_price (0 or more), price_per_extra_unit (0 or more), units_used (0 or more). Library: OverageCost.Compute(OverageCost.ParseCsv(text), flagPct) returns one ToolResult per tool and the totals. Command line: overagecost tools.csv --flag-pct 70 (in the example below the project is run from source). In the sample, Tool B used exactly 70% of its included amount, which is not above the 70% line, so it is not marked over.

```
$ dotnet run --project src/OneGTMLab.OverageCost -- sample.csv --flag-pct 70
overage per tool (your figures; "over" = used is above included x 70%)
tool    included  used   usage  overage_units  overage_cost   total  per_used_unit  flag
Tool C       200   380  190.0%            180         90.00  110.00         0.2895  over
Tool A      1000  1200  120.0%            200         10.00   59.00         0.0492  over
Tool D         0    50     n/a             50          5.00    5.00         0.1000  over
Tool B      5000  3500   70.0%              0          0.00   99.00         0.0283
Tool E       100     0    0.0%              0          0.00   10.00            n/a
Tool F       400   300   75.0%              0          0.00   30.00         0.1000  over

tools: 6
total base: 208.00
total overage cost: 105.00
grand total: 313.00
tools flagged over: 4
```

## Test

```
dotnet run --project tests
```

Offline, no network calls, no dependencies beyond the language runtime. MIT licensed.
