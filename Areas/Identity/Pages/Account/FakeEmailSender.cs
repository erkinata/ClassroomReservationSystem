using Microsoft.AspNetCore.Identity.UI.Services;
using System.Threading.Tasks;

namespace ClassApp.Areas.Identity.Pages.Account
{
    public class FakeEmailSender : IEmailSender
    {
        public Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            // Gerçek bir e-posta gönderme işlemi yapılmıyor.
            Console.WriteLine($"[FakeEmailSender] To: {email}, Subject: {subject}");
            return Task.CompletedTask;
        }
    }
}