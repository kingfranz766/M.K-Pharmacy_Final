namespace MK.Pharmacy.Models
{
    public static class UserRole
    {
        public const string User = "User";
        public const string Admin = "Admin";
        public const string SuperAdmin = "SuperAdmin";

        public static readonly string[] AllRoles = { User, Admin, SuperAdmin };

        public static bool IsValidRole(string role)
        {
            return AllRoles.Contains(role);
        }
    }
}
