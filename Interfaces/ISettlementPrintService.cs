using System.Threading.Tasks;
using StaffPortal.Models;

namespace StaffPortal.Interfaces;

public interface ISettlementPrintService
{
    Task<SettlementPrintData?> GetAsync(long contractRef);
    Task<string?> GetPrintUserNameAsync(int userId);
}
