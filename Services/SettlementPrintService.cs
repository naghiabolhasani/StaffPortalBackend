using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using StaffPortal.Interfaces;
using StaffPortal.Models;

namespace StaffPortal.Services;

public sealed class SettlementPrintService : ISettlementPrintService
{
    private readonly string _connectionString;

    public SettlementPrintService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
    }

    public async Task<string?> GetPrintUserNameAsync(int userId)
    {
        const string sql = @"SELECT U.FullName
FROM DarikAssistant.app.Users A
LEFT JOIN Leasing.dbo.UGSInfo U ON U.Serial = A.DarikUserRef
WHERE A.Id = @UserId;";
        await using var connection = new SqlConnection(_connectionString);
        return await connection.QueryFirstOrDefaultAsync<string?>(sql, new { UserId = userId });
    }

    public async Task<SettlementPrintData?> GetAsync(long contractRef)
    {
        const string sql = @"
DECLARE @TodayDate int = CONVERT(int, FORMAT(GETDATE(), 'yyyyMMdd', 'fa-ir'));
SELECT @TodayDate AS ClearDate, C.ContractNo,
       CONCAT(CU.FName, N' ', CU.LName, ISNULL(CS.ContractAccessorials, '')) AS FullCustomerName,
       CU.NationalCode, Contacts.Mobile1 AS CustomerMobile, BP.PrtName,
       CONCAT(Car.CarName, N' ', Car.CarModel) AS FullRentName, Agency.AgnName AS ShobeyeAmel,
       FirstPayment.Amount AS InstallmentPrc, Installments.Duration, I.Step, I.Rate AS RatePrc,
       Installments.Debt AS DebtPrc, Payments.Profit AS ProfitPrc,
       Leasing.dbo.GetSumInstallment(C.Serial) + Payments.Profit AS SumDebtProfit,
       ISNULL(Imports.SumImport, 0) AS SumImport, Payments.CntPayed, L.SuspendCount AS CntSuspend,
       L.InsBody AS SumInsBodyPrc, L.SumInsPostScript AS PostScript,
       ISNULL(Ins.Total, 0) + ISNULL(Posts.Total, 0) AS InsAndPostScriptsAmount,
       CASE WHEN C.Status = 11 THEN L.Forfeit ELSE Penalties.Total END AS Forfeit,
       CASE WHEN C.Status = 11 THEN L.Forfeit ELSE Penalties.Total END - L.PayDelayForfeit - L.SumExcusableForfeit AS RemainDelayForfeit,
       CASE WHEN L.SumAmount1DeathDuties + L.SumAmount2DeathDuties + L.SumAmount3DeathDuties <> 0
            THEN L.SumAmount1DeathDuties + L.SumAmount2DeathDuties + L.SumAmount3DeathDuties - L.DeathDuties - L.SumVatInCash
            ELSE 0 END + L.ClearDeathDuties AS ClearDeathDuties,
       L.FeeAmount AS ClearFeePrc, L.DayProfit AS DalyProfitPrc,
       ISNULL(FutureProfit.Total, 0) AS FutureProfit_90darsad, C.RegisterCost,
       L.SumWageAmount AS AllWage, L.SumInstallmentSuspend, C.RequestDate, C.RatificationDate,
       CASE WHEN C.Status = 11 THEN L.SamanProfit ELSE Penalties.SamanProfit END AS SamanProfit,
       CASE WHEN C.Status = 11 THEN L.SamanForfeit ELSE Penalties.SamanForfeit END AS SamanForfeit,
       CASE WHEN C.Status = 11 THEN L.ClearAmount ELSE L.ClearAmount - ISNULL(L.Forfeit, 0) + ISNULL(Penalties.Total, 0) END AS ClearAmountPrc,
       CASE WHEN C.Status = 11 THEN 1 ELSE Penalties.Cnt END AS PenaltyCount,
       CASE WHEN C.Status = 11 THEN 1 ELSE Penalties.ValidCnt END AS ValidPenaltyCount
FROM Leasing.dbo.FUNContract C
INNER JOIN Leasing.dbo.FUNCustomer CU ON CU.Serial = C.CifRef
INNER JOIN Leasing.dbo.[Clear#] L ON L.ContractRef = C.Serial
INNER JOIN Leasing.dbo.[Installment#] I ON I.ContractRef = C.Serial
LEFT JOIN Leasing.dbo.[ContractStatus#] CS ON CS.ContractRef = C.Serial
LEFT JOIN Leasing.dbo.BASProtocolDetail PD ON PD.Serial = C.PrtDetailRef
LEFT JOIN Leasing.dbo.BASProtocol BP ON BP.Serial = PD.ProtocolRef
LEFT JOIN Leasing.dbo.BASAgency Agency ON Agency.Serial = C.DeliverAgnRef
OUTER APPLY (SELECT TOP (1) Mobile1 FROM Leasing.dbo.FunCustomerContacts WHERE CifRef = C.CifRef AND ConcatType = 2431 ORDER BY Mobile1) Contacts
OUTER APPLY (SELECT TOP (1) Car.CarName, Car.CarModel FROM Leasing.dbo.FUNRequest R
             JOIN Leasing.dbo.BASCar Car ON Car.Serial = R.RentRef WHERE R.ContractRef = C.Serial AND R.Seq = 1 ORDER BY R.Serial) Car
OUTER APPLY (SELECT SUM(Amount) AS SumImport FROM Leasing.dbo.ACCImport WHERE ContractRef = C.Serial) Imports
OUTER APPLY (SELECT ISNULL(SUM(Debt), 0) AS Debt, ISNULL(MAX(Duration), 0) AS Duration
             FROM Leasing.dbo.FUNInstallment WHERE ContractRef = C.Serial) Installments
OUTER APPLY (SELECT ISNULL(SUM(Profit), 0) AS Profit, COUNT(CASE WHEN Pay > 0 THEN 1 END) AS CntPayed
             FROM Leasing.dbo.FUNPayment WHERE ContractRef = C.Serial) Payments
OUTER APPLY (SELECT TOP (1) Debt + Profit + Insurance + Fee + InsuranceProfit + LackSurplus AS Amount
             FROM Leasing.dbo.FUNPayment WHERE ContractRef = C.Serial ORDER BY [Row]) FirstPayment
OUTER APPLY (SELECT SUM(InsAmount) AS Total FROM Leasing.dbo.INSInsurance WHERE ContractRef = C.Serial AND InsStatus = 2) Ins
OUTER APPLY (SELECT SUM(P.NewValue) AS Total FROM Leasing.dbo.INSPostScript P
             JOIN Leasing.dbo.INSInsurance X ON X.Serial = P.InsRef
             WHERE X.ContractRef = C.Serial AND X.InsStatus = 2) Posts
OUTER APPLY (SELECT SUM(CONVERT(decimal(28,2), Profit) * 0.9) AS Total FROM Leasing.dbo.FUNPayment
             WHERE ContractRef = C.Serial AND ShouldPayDate >
                   CASE WHEN C.Status = 11 AND ISNULL(C.ClearDate, 0) > 0 THEN C.ClearDate ELSE @TodayDate END) FutureProfit
OUTER APPLY (
    SELECT SUM(D.NewForfeit) AS Total,
           SUM(D.NewForfeit - Parts.SamanForfeit) AS SamanProfit,
           SUM(Parts.SamanForfeit) AS SamanForfeit,
           COUNT(*) AS Cnt,
           COUNT(CASE WHEN P.Serial IS NOT NULL AND D.NewForfeit IS NOT NULL
                           AND D.NewBacking IS NOT NULL AND D.PayAmount IS NOT NULL AND D.InstallmentAmount IS NOT NULL
                           AND TRY_CONVERT(int, D.ShouldPayDate) IS NOT NULL AND TRY_CONVERT(int, D.NoteDate) IS NOT NULL
                           AND FI.InstallmentCount = 1 AND CalcProtocol.Serial IS NOT NULL
                           AND Parts.SamanForfeit IS NOT NULL
                      THEN 1 END) AS ValidCnt
    FROM dbo.CalculatePaymentForfit D
    LEFT JOIN Leasing.dbo.FUNPayment P ON P.Serial = D.FunPaymentRef AND P.ContractRef = D.ContractRef
    LEFT JOIN Leasing.dbo.FUNContract CalcContract ON CalcContract.Serial = D.ContractRef
    LEFT JOIN Leasing.dbo.BASProtocolDetail CalcDetail ON CalcDetail.Serial = CalcContract.PrtDetailRef
    LEFT JOIN Leasing.dbo.BASProtocol CalcProtocol ON CalcProtocol.Serial = CalcDetail.ProtocolRef
    OUTER APPLY (
        SELECT COUNT(*) AS InstallmentCount, MAX(Rate) AS Rate, MAX(Debt) AS Debt
        FROM Leasing.dbo.FUNInstallment WHERE ContractRef = D.ContractRef
    ) FI
    OUTER APPLY (
        SELECT CASE WHEN CalcProtocol.ForfeitRateCoef = (SELECT Serial FROM Leasing.dbo.BASLookup WHERE Type = 'ForfeitRateCoef' AND Code = 0 AND VendeeRef = 1)
                    THEN CASE WHEN CalcProtocol.ForfeitRate >= 0 AND CalcProtocol.ForfeitRate < 1 THEN CalcProtocol.ForfeitRate ELSE 1 END
                    ELSE CalcProtocol.ForfeitRate END AS ProfitRate,
               D.InstallmentAmount AS DelayAmount,
               D.InstallmentAmount AS EarlyAmount,
               (SELECT fld_Value FROM Leasing.dbo.BasSystemSettings WHERE fld_Variable = 'ForfeitHolidays') AS Holidays,
               TRY_CONVERT(int, D.ShouldPayDate) AS DueDate,
               TRY_CONVERT(int, D.NoteDate) AS NoteDate
    ) Inputs
    OUTER APPLY (
        SELECT CASE
          WHEN D.PayAmount > 0 AND Inputs.NoteDate > 0 AND ISNULL(CalcContract.ClearDate, 0) > 0
               AND Inputs.DueDate > CalcContract.ClearDate AND CalcContract.ClearDate < Inputs.NoteDate
          THEN D.NewForfeit - ISNULL(Leasing.dbo.Calc_Forfeit(Inputs.EarlyAmount, Inputs.ProfitRate,
               0, 0, 0, 0, 0, 0, Leasing.dbo.Calc_diff_of_dates(Inputs.NoteDate, CalcContract.ClearDate, 1),
               0, 0, FI.Rate, Inputs.Holidays, FI.Debt, CalcProtocol.ForfeitRateCoef), 0)
          WHEN D.NewForfeit > 0 AND D.PayAmount > 0 AND Inputs.NoteDate > 0 AND CalcContract.PassWay <> 3
          THEN D.NewForfeit - ISNULL(Leasing.dbo.Calc_Forfeit(Inputs.DelayAmount, Inputs.ProfitRate,
               0, 0, 0, 0, 0, 0, D.NewBacking, 0, 0, FI.Rate, Inputs.Holidays, FI.Debt, CalcProtocol.ForfeitRateCoef), 0)
          WHEN D.NewForfeit > 0 AND D.PayAmount > 0 AND Inputs.NoteDate > 0 AND CalcContract.PassWay = 3
          THEN D.NewForfeit - ROUND(D.NewForfeit * CASE
               WHEN CalcProtocol.ForfeitRateCoef = (SELECT Serial FROM Leasing.dbo.BASLookup WHERE Type = 'ForfeitRateCoef' AND Code = 0 AND VendeeRef = 1)
               THEN CASE WHEN CalcProtocol.ForfeitRateConst = 9999 THEN 0 ELSE
                    (FI.Rate * Inputs.ProfitRate) / NULLIF((FI.Rate * Inputs.ProfitRate) + CalcProtocol.ForfeitRateConst +
                    CASE WHEN CalcProtocol.ForfeitRate > 1 THEN 1 - CalcProtocol.ForfeitRate ELSE 0 END, 0) END
               ELSE CalcProtocol.ForfeitRate / NULLIF(CalcProtocol.ForfeitRate + CalcProtocol.ForfeitRateConst, 0) END, 0)
          WHEN D.PayAmount = 0 AND ISNULL(CalcContract.ClearDate, 0) = 0 AND Inputs.DueDate < @TodayDate
          THEN D.NewForfeit - ISNULL(Leasing.dbo.Calc_Forfeit(Inputs.DelayAmount, Inputs.ProfitRate,
               0, 0, 0, 0, 0, 0, 0, @TodayDate, Inputs.DueDate, FI.Rate, Inputs.Holidays, FI.Debt, CalcProtocol.ForfeitRateCoef), 0)
          WHEN D.PayAmount = 0 AND ISNULL(CalcContract.ClearDate, 0) > 0 AND Inputs.DueDate < CalcContract.ClearDate
          THEN D.NewForfeit - ISNULL(Leasing.dbo.Calc_Forfeit(Inputs.DelayAmount, Inputs.ProfitRate,
               0, 0, 0, 0, 0, 0, 0, CalcContract.ClearDate, Inputs.DueDate, FI.Rate, Inputs.Holidays, FI.Debt, CalcProtocol.ForfeitRateCoef), 0)
          ELSE 0 END AS SamanForfeit
    ) Parts
    WHERE D.ContractRef = C.Serial AND ISNULL(C.Status, 0) <> 11
) Penalties
WHERE C.Serial = @ContractRef;

SELECT Cash.NoteNo, Cash.Amount, Cash.NoteDate, Cash.Vosooldate,
       Behalf.Title AS BehalfTitle, CashType.Title AS [Type], Cash.Dsr, CashStatus.Title AS [Status]
FROM Leasing.dbo.FUNCash Cash
LEFT JOIN Leasing.dbo.BASLookup Behalf ON Behalf.Code = Cash.BehalfRef AND Behalf.Type = 'Behalf'
LEFT JOIN Leasing.dbo.BASLookup CashType ON CashType.Code = Cash.Type AND CashType.Type = 'CashType'
LEFT JOIN Leasing.dbo.BASLookup CashStatus ON CashStatus.Code = Cash.TreStatus AND CashStatus.Type = 'chequestatus'
WHERE Cash.ContractRef = @ContractRef ORDER BY Cash.NoteDate, Cash.NoteNo;

SELECT COALESCE(NULLIF(Lookup.Title, ''), N'نامشخص') AS Title,
       COUNT(*) AS WageCount, SUM(Wage.WageAmount) AS SumWageAmount
FROM Leasing.dbo.FUNWage Wage
LEFT JOIN Leasing.dbo.BASLookup Lookup ON Lookup.Serial = Wage.WageType AND Lookup.Type = 'WageType'
WHERE Wage.ContractRef = @ContractRef AND (Wage.Status <> 3 OR Wage.Status IS NULL)
GROUP BY Lookup.Title, Wage.WageType ORDER BY Lookup.Title;";

        await using var connection = new SqlConnection(_connectionString);
        using var results = await connection.QueryMultipleAsync(sql, new { ContractRef = contractRef }, commandTimeout: 120);
        var values = (IDictionary<string, object?>?)await results.ReadFirstOrDefaultAsync();
        if (values == null) return null;
        if (Convert.ToInt32(values["PenaltyCount"]) == 0)
            throw new InvalidOperationException("جزئیات محاسبه مجدد جریمه برای قرارداد موجود نیست.");
        if (Convert.ToInt32(values["ValidPenaltyCount"]) != Convert.ToInt32(values["PenaltyCount"]))
            throw new InvalidOperationException("اطلاعات اقساط برای محاسبه سود و جریمه ثمن کامل نیست.");
        values.Remove("PenaltyCount");
        values.Remove("ValidPenaltyCount");
        var payments = (await results.ReadAsync()).ToList();
        var wages = (await results.ReadAsync()).ToList();
        return new SettlementPrintData
        {
            Values = new Dictionary<string, object?>(values, StringComparer.OrdinalIgnoreCase),
            Payments = payments,
            Wages = wages
        };
    }
}
