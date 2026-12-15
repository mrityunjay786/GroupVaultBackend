namespace GroupVaultBackend.Models
{
    public class UserSession
    {
        public int UserId { get; set; }
        public int TenantId { get; set; }
        public string TenantCode { get; set; } = string.Empty;
        public string TenantName { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty; // "ADMIN" or "USER"
    }
}