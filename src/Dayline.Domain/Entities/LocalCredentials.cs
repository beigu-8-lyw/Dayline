namespace Dayline.Domain.Entities;

public class LocalCredentials
{
    public Guid UserId { get; set; }
    public string Account { get; set; }=string.Empty;   
    public string  AccountNormalized { get; set; }=string.Empty;
    public string PasswordHash { get; set; }=string.Empty;
    public DateTime UpdatedAt { get; set; }
    public AppUser appUser { get; set; }=null!;

}