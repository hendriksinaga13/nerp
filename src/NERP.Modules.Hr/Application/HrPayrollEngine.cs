using NERP.Modules.Hr.Domain;

namespace NERP.Modules.Hr.Application;

/// <summary>
/// Pure deterministic decimal-only statutory payroll calculator implementing:
/// - Indonesian PP 58/2023 &amp; PMK 168/2023 PPh 21 TER (Categories A, B, C)
/// - BPJS Kesehatan (4% employer / 1% employee capped) &amp; BPJS Ketenagakerjaan (JHT, JP capped, JKK, JKM)
/// - UU Cipta Kerja / PP 35/2021 Overtime (1/173 * hourly multiplier)
/// </summary>
public static class HrPayrollEngine
{
    public static string MapPtkpToTerCategory(PtkpStatus ptkp) => ptkp switch
    {
        PtkpStatus.TK0 or PtkpStatus.TK1 or PtkpStatus.K0 => "A",
        PtkpStatus.TK2 or PtkpStatus.TK3 or PtkpStatus.K1 or PtkpStatus.K2 => "B",
        PtkpStatus.K3 => "C",
        _ => "A"
    };

    /// <summary>
    /// Resolves PPh 21 TER rate (%) per PP 58/2023 &amp; PMK 168/2023 (or tenant override brackets).
    /// </summary>
    public static decimal ResolveTerRatePercent(
        string terCategory,
        decimal grossTaxableMonthly,
        IReadOnlyList<Pph21TerBracketRecord>? customBrackets = null)
    {
        if (grossTaxableMonthly <= 0m) return 0m;

        var cat = terCategory.Trim().ToUpperInvariant();
        if (customBrackets is { Count: > 0 })
        {
            var matched = customBrackets
                .Where(b => b.TerCategory.Equals(cat, StringComparison.OrdinalIgnoreCase))
                .OrderBy(b => b.MinGrossMonthly)
                .FirstOrDefault(b => grossTaxableMonthly >= b.MinGrossMonthly
                                     && (!b.MaxGrossMonthly.HasValue || grossTaxableMonthly <= b.MaxGrossMonthly.Value));
            if (matched is not null) return matched.TaxRatePercent;
        }

        return cat switch
        {
            "A" => grossTaxableMonthly switch
            {
                <= 5_400_000m => 0.00m,
                <= 5_650_000m => 0.25m,
                <= 5_950_000m => 0.50m,
                <= 6_300_000m => 0.75m,
                <= 6_750_000m => 1.00m,
                <= 7_500_000m => 1.25m,
                <= 8_550_000m => 1.50m,
                <= 9_650_000m => 1.75m,
                <= 10_050_000m => 2.00m,
                <= 10_350_000m => 2.25m,
                <= 10_700_000m => 2.50m,
                <= 11_050_000m => 3.00m,
                <= 11_600_000m => 3.50m,
                <= 12_500_000m => 4.00m,
                <= 13_750_000m => 5.00m,
                <= 15_100_000m => 6.00m,
                <= 16_950_000m => 7.00m,
                <= 19_750_000m => 8.00m,
                <= 24_150_000m => 9.00m,
                <= 26_450_000m => 10.00m,
                <= 28_000_000m => 11.00m,
                <= 30_050_000m => 12.00m,
                <= 32_400_000m => 13.00m,
                <= 35_400_000m => 14.00m,
                <= 39_100_000m => 15.00m,
                <= 43_850_000m => 16.00m,
                <= 47_800_000m => 17.00m,
                <= 51_400_000m => 18.00m,
                <= 56_300_000m => 19.00m,
                <= 62_200_000m => 20.00m,
                <= 68_600_000m => 21.00m,
                <= 77_500_000m => 22.00m,
                <= 89_000_000m => 23.00m,
                <= 103_000_000m => 24.00m,
                <= 125_000_000m => 25.00m,
                <= 157_000_000m => 26.00m,
                <= 206_000_000m => 27.00m,
                <= 337_000_000m => 28.00m,
                <= 454_000_000m => 29.00m,
                <= 550_000_000m => 30.00m,
                <= 695_000_000m => 31.00m,
                <= 910_000_000m => 32.00m,
                <= 1_400_000_000m => 33.00m,
                _ => 34.00m
            },
            "B" => grossTaxableMonthly switch
            {
                <= 6_200_000m => 0.00m,
                <= 6_500_000m => 0.25m,
                <= 6_850_000m => 0.50m,
                <= 7_300_000m => 0.75m,
                <= 9_200_000m => 1.00m,
                <= 10_750_000m => 1.50m,
                <= 11_250_000m => 2.00m,
                <= 11_600_000m => 2.50m,
                <= 12_600_000m => 3.00m,
                <= 13_600_000m => 4.00m,
                <= 14_950_000m => 5.00m,
                <= 16_400_000m => 6.00m,
                <= 18_450_000m => 7.00m,
                <= 21_850_000m => 8.00m,
                <= 26_000_000m => 9.00m,
                <= 27_700_000m => 10.00m,
                <= 29_350_000m => 11.00m,
                <= 31_450_000m => 12.00m,
                <= 33_950_000m => 13.00m,
                <= 37_100_000m => 14.00m,
                <= 41_100_000m => 15.00m,
                <= 45_800_000m => 16.00m,
                <= 49_500_000m => 17.00m,
                <= 53_800_000m => 18.00m,
                <= 58_500_000m => 19.00m,
                <= 64_000_000m => 20.00m,
                <= 71_000_000m => 21.00m,
                <= 80_000_000m => 22.00m,
                <= 93_000_000m => 23.00m,
                <= 109_000_000m => 24.00m,
                <= 129_000_000m => 25.00m,
                <= 163_000_000m => 26.00m,
                <= 211_000_000m => 27.00m,
                <= 374_000_000m => 28.00m,
                <= 459_000_000m => 29.00m,
                <= 555_000_000m => 30.00m,
                <= 704_000_000m => 31.00m,
                <= 957_000_000m => 32.00m,
                <= 1_405_000_000m => 33.00m,
                _ => 34.00m
            },
            "C" => grossTaxableMonthly switch
            {
                <= 6_600_000m => 0.00m,
                <= 6_950_000m => 0.25m,
                <= 7_350_000m => 0.50m,
                <= 7_800_000m => 0.75m,
                <= 8_850_000m => 1.00m,
                <= 9_800_000m => 1.25m,
                <= 10_950_000m => 1.50m,
                <= 11_200_000m => 1.75m,
                <= 12_050_000m => 2.00m,
                <= 12_950_000m => 3.00m,
                <= 14_150_000m => 4.00m,
                <= 15_550_000m => 5.00m,
                <= 17_050_000m => 6.00m,
                <= 19_500_000m => 7.00m,
                <= 22_700_000m => 8.00m,
                <= 26_600_000m => 9.00m,
                <= 28_100_000m => 10.00m,
                <= 30_100_000m => 11.00m,
                <= 32_600_000m => 12.00m,
                <= 35_400_000m => 13.00m,
                <= 38_900_000m => 14.00m,
                <= 43_000_000m => 15.00m,
                <= 47_400_000m => 16.00m,
                <= 51_200_000m => 17.00m,
                <= 55_800_000m => 18.00m,
                <= 60_400_000m => 19.00m,
                <= 66_700_000m => 20.00m,
                <= 74_500_000m => 21.00m,
                <= 83_200_000m => 22.00m,
                <= 95_600_000m => 23.00m,
                <= 110_000_000m => 24.00m,
                <= 134_000_000m => 25.00m,
                <= 169_000_000m => 26.00m,
                <= 221_000_000m => 27.00m,
                <= 390_000_000m => 28.00m,
                <= 463_000_000m => 29.00m,
                <= 561_000_000m => 30.00m,
                <= 709_000_000m => 31.00m,
                <= 965_000_000m => 32.00m,
                <= 1_419_000_000m => 33.00m,
                _ => 34.00m
            },
            _ => 0m
        };
    }

    public static decimal ComputeOvertimePay(
        decimal baseSalaryMonthly,
        decimal approvedOvertimeHours,
        decimal overtimeDivisor,
        decimal firstHourMultiplier,
        decimal subsequentMultiplier)
    {
        if (baseSalaryMonthly <= 0m || approvedOvertimeHours <= 0m || overtimeDivisor <= 0m) return 0m;
        var hourlyWage = baseSalaryMonthly / overtimeDivisor;
        var firstHour = Math.Min(1m, approvedOvertimeHours);
        var restHours = Math.Max(0m, approvedOvertimeHours - 1m);
        var total = (firstHour * firstHourMultiplier * hourlyWage) + (restHours * subsequentMultiplier * hourlyWage);
        return decimal.Round(total, 2, MidpointRounding.AwayFromZero);
    }

    public static PayrollItemRecord CalculateItem(
        Guid tenantId,
        Guid payrollRunId,
        EmployeeRecord emp,
        HrTerritoryRecord territory,
        PayrollPolicyRecord policy,
        decimal approvedOvertimeHours,
        decimal unpaidLeaveDays,
        decimal benefitEmployerTaxable,
        decimal benefitEmployerNonTaxable,
        decimal benefitEmployeeDeduction,
        IReadOnlyList<Pph21TerBracketRecord>? customBrackets,
        DateTimeOffset nowUtc)
    {
        var baseSalary = emp.BaseSalaryMonthly;
        var overtimePay = ComputeOvertimePay(
            baseSalary,
            approvedOvertimeHours,
            territory.OvertimeDivisor,
            policy.OvertimeFirstHourMultiplier,
            policy.OvertimeSubsequentMultiplier);

        var unpaidLeaveDeduction = unpaidLeaveDays > 0m
            ? decimal.Round((baseSalary / 22m) * unpaidLeaveDays, 2, MidpointRounding.AwayFromZero)
            : 0m;

        var bpjsKesBase = policy.BpjsKesSalaryCap > 0m ? Math.Min(baseSalary, policy.BpjsKesSalaryCap) : baseSalary;
        var bpjsKesEmployer = decimal.Round(bpjsKesBase * policy.BpjsKesEmployerRate, 2, MidpointRounding.AwayFromZero);
        var bpjsKesEmployee = decimal.Round(bpjsKesBase * policy.BpjsKesEmployeeRate, 2, MidpointRounding.AwayFromZero);

        var bpjsJpBase = policy.BpjsJpSalaryCap > 0m ? Math.Min(baseSalary, policy.BpjsJpSalaryCap) : baseSalary;
        var jhtEmployer = decimal.Round(baseSalary * policy.BpjsJhtEmployerRate, 2, MidpointRounding.AwayFromZero);
        var jhtEmployee = decimal.Round(baseSalary * policy.BpjsJhtEmployeeRate, 2, MidpointRounding.AwayFromZero);
        var jpEmployer = decimal.Round(bpjsJpBase * policy.BpjsJpEmployerRate, 2, MidpointRounding.AwayFromZero);
        var jpEmployee = decimal.Round(bpjsJpBase * policy.BpjsJpEmployeeRate, 2, MidpointRounding.AwayFromZero);
        var jkkEmployer = decimal.Round(baseSalary * policy.BpjsJkkEmployerRate, 2, MidpointRounding.AwayFromZero);
        var jkmEmployer = decimal.Round(baseSalary * policy.BpjsJkmEmployerRate, 2, MidpointRounding.AwayFromZero);

        var bpjsTkEmployer = jhtEmployer + jpEmployer + jkkEmployer + jkmEmployer;
        var bpjsTkEmployee = jhtEmployee + jpEmployee;

        // Per PMK 168/2023: Gross taxable income for PPh 21 TER includes base salary + overtime + taxable benefits + employer BPJS Kesehatan + JKK + JKM
        var grossPay = decimal.Round(
            Math.Max(0m, baseSalary + overtimePay + benefitEmployerTaxable + benefitEmployerNonTaxable - unpaidLeaveDeduction),
            2,
            MidpointRounding.AwayFromZero);

        var taxableGrossForTer = decimal.Round(
            Math.Max(0m, baseSalary + overtimePay + benefitEmployerTaxable - unpaidLeaveDeduction + bpjsKesEmployer + jkkEmployer + jkmEmployer),
            2,
            MidpointRounding.AwayFromZero);

        var terCategory = MapPtkpToTerCategory(emp.PtkpStatus);
        var terRate = policy.EnablePph21Ter
            ? ResolveTerRatePercent(terCategory, taxableGrossForTer, customBrackets)
            : 0m;
        var pph21Tax = policy.EnablePph21Ter
            ? decimal.Round(taxableGrossForTer * (terRate / 100m), 2, MidpointRounding.AwayFromZero)
            : 0m;

        var totalBenefitEmployer = decimal.Round(benefitEmployerTaxable + benefitEmployerNonTaxable, 2, MidpointRounding.AwayFromZero);
        var totalBenefitEmployee = decimal.Round(benefitEmployeeDeduction, 2, MidpointRounding.AwayFromZero);
        var totalDeductions = decimal.Round(bpjsKesEmployee + bpjsTkEmployee + totalBenefitEmployee + pph21Tax, 2, MidpointRounding.AwayFromZero);
        var netTakeHomePay = decimal.Round(Math.Max(0m, grossPay - totalDeductions), 2, MidpointRounding.AwayFromZero);

        return new PayrollItemRecord(
            Guid.NewGuid(),
            tenantId,
            payrollRunId,
            emp.Id,
            emp.EmployeeCode,
            emp.FullName,
            emp.PtkpStatus,
            baseSalary,
            approvedOvertimeHours,
            overtimePay,
            unpaidLeaveDays,
            unpaidLeaveDeduction,
            decimal.Round(benefitEmployerTaxable, 2, MidpointRounding.AwayFromZero),
            decimal.Round(benefitEmployerNonTaxable, 2, MidpointRounding.AwayFromZero),
            grossPay,
            bpjsKesEmployer,
            bpjsKesEmployee,
            bpjsTkEmployer,
            bpjsTkEmployee,
            totalBenefitEmployer,
            totalBenefitEmployee,
            terCategory,
            terRate,
            pph21Tax,
            totalDeductions,
            netTakeHomePay,
            nowUtc);
    }
}
