using System.Collections.Generic;
using System.Threading.Tasks;
using StaffPortal.Models;

namespace StaffPortal.Interfaces;

public interface IPermissionService
{
    /// <summary>
    /// بررسی یک مجوز خاص برای کاربر
    /// </summary>
    Task<bool> HasPermissionAsync(int userId, string permissionName);
<<<<<<< HEAD
    Task<bool> IsSuperAdminAsync(int userId);
=======
>>>>>>> 59d41ee607c1efdb7aa7a67d32c7caafd4310250

    /// <summary>
    /// دریافت تمام مجوزهای کاربر (برای ارسال به فرانت)
    /// </summary>
    Task<List<UserPermissionDto>> GetUserPermissionsAsync(int userId);

    /// <summary>
    /// پاک کردن کش مجوزهای یک کاربر
    /// </summary>
    void InvalidateUserCache(int userId);
<<<<<<< HEAD
}
=======
}
>>>>>>> 59d41ee607c1efdb7aa7a67d32c7caafd4310250
