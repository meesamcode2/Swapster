using System.Net;
using System.Net.Mail;

namespace Swapster.Services
{
    public class EmailService
    {
        private readonly string _fromEmail;
        private readonly string _appPassword;
        public EmailService(IConfiguration configuration)
        {
            _fromEmail =
                configuration["EmailSettings:FromEmail"] ?? string.Empty;

            _appPassword =
                configuration["EmailSettings:AppPassword"] ?? string.Empty;
        }

        public bool SendEmail(string toEmail, string subject, string body)
        {
            if (string.IsNullOrWhiteSpace(_fromEmail) ||
                string.IsNullOrWhiteSpace(_appPassword))
            {
                Console.WriteLine(
                    "EMAIL ERROR: EmailSettings:FromEmail or EmailSettings:AppPassword is not set.");

                return false;
            }

            try
            {
                using (var smtp = new SmtpClient("smtp.gmail.com", 587))
                {
                    smtp.EnableSsl = true;
                    smtp.Credentials = new NetworkCredential(_fromEmail, _appPassword);

                    using (var message = new MailMessage())
                    {
                        message.From = new MailAddress(_fromEmail, "Swapster");
                        message.To.Add(toEmail);
                        message.Subject = subject;
                        message.Body = body;
                        message.IsBodyHtml = true;
                        message.SubjectEncoding = System.Text.Encoding.UTF8;
                        message.BodyEncoding = System.Text.Encoding.UTF8;

                        smtp.Send(message);
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("EMAIL ERROR: " + ex.Message);
                return false;
            }
        }
    }
}
