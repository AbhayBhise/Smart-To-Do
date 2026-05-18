namespace SmartTodoList.Services
{
    public interface IForgotPasswordRateLimiter
    {
        bool IsAllowed(string ipAddress, string email);
    }
}
