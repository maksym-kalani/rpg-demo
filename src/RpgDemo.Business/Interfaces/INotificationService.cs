namespace RpgDemo.Business.Interfaces;

public interface INotificationService
{
    Task SendPasswordResetTokenAsync(string email, string token);
}
