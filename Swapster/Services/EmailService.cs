using System.Net;
using System.Net.Mail;

namespace Swapster.Services
{
    public class EmailService
    {
        private readonly string _fromEmail;
        private readonly string _appPassword;

        public string LastError { get; private set; } = string.Empty;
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
                LastError =
                    "EmailSettings:AppPassword is not set (User Secrets or Azure setting is empty).";

                Console.WriteLine("EMAIL ERROR: " + LastError);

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
                LastError = ex.InnerException == null
                    ? ex.Message
                    : ex.Message + " | " + ex.InnerException.Message;

                Console.WriteLine("EMAIL ERROR: " + LastError);
                return false;
            }
        }
    }
}
