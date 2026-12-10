using System;
using System.Net;

namespace Swapster.Services
{
    public static class EmailTemplates
    {
        private const string Brand = "#6674ff";
        private const string Accent = "#d9573b";


        public static string WelcomeVerification(
            string username,
            string verificationLink,
            int expiryHours = 24)
        {
            string name = SafeName(username);
            string link = WebUtility.HtmlEncode(verificationLink);

            string body = $@"
                {Paragraph("We're so happy you're here! &#128075;", "16px", "#374151", "16px")}

                {Paragraph("You've just joined a community where people swap skills instead of paying for courses. There's one small step left: please confirm that this email address belongs to you.")}

                {Button(link, "Verify my email &rarr;")}

                {Note($"This link expires in {expiryHours} hours.")}

                <!-- What's next -->
                <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" border=""0"" style=""background-color:#f5f7ff;border:1px solid #e5e9ff;border-radius:18px;"">
                    <tr>
                        <td style=""padding:22px 24px 6px;"">
                            <div style=""font-size:13px;font-weight:800;letter-spacing:1px;text-transform:uppercase;color:{Brand};"">
                                What's next
                            </div>
                        </td>
                    </tr>

                    {Step("1", "Set up your profile", "Add a photo, your location and when you're free.")}
                    {Step("2", "Add your skills", "Tell us what you can teach and what you want to learn.")}
                    {Step("3", "Start swapping", "Get matched, send requests and learn together.")}

                    <tr><td style=""height:10px;line-height:10px;font-size:0;"">&nbsp;</td></tr>
                </table>

                {FallbackLink(link)}

                {SignOff("Happy swapping,")}";

            return Layout(
                title: "Welcome to Swapster",
                preheader: $"Welcome aboard, {name}! Confirm your email to start swapping skills on Swapster.",
                emoji: "&#127881;",
                heading: $"Welcome to Swapster, {name}!",
                subheading: "Teach what you know. Learn what you love.",
                bodyHtml: body,
                footerNote: "You're receiving this because someone signed up for Swapster with this email. If that wasn't you, you can safely ignore this message.");
        }

        public static string PasswordReset(
            string username,
            string resetLink,
            int expiryMinutes = 15)
        {
            string name = SafeName(username);
            string link = WebUtility.HtmlEncode(resetLink);

            string body = $@"
                {Paragraph($"Hi {name},", "16px", "#374151", "16px")}

                {Paragraph("We received a request to reset the password for your Swapster account. Click the button below to choose a new one.")}

                {Button(link, "Reset my password &rarr;")}

                {Note($"For your security, this link expires in {expiryMinutes} minutes and can only be used once.")}

                <!-- Security box -->
                <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" border=""0"" style=""background-color:#fff8f5;border:1px solid #fbe0d8;border-radius:18px;"">
                    <tr>
                        <td style=""padding:20px 24px;"">
                            <div style=""font-size:13px;font-weight:800;letter-spacing:1px;text-transform:uppercase;color:{Accent};margin-bottom:10px;"">
                                &#128737;&#65039; Didn't ask for this?
                            </div>
                            <div style=""font-size:14px;line-height:1.7;color:#4b5563;"">
                                You can safely ignore this email &mdash; your password will stay the same.
                                Never share this link with anyone. The Swapster team will never ask for your password.
                            </div>
                        </td>
                    </tr>
                </table>

                {FallbackLink(link)}

                {SignOff("Stay safe,")}";

            return Layout(
                title: "Reset your Swapster password",
                preheader: "Use this link to reset your Swapster password. It expires soon.",
                emoji: "&#128272;",
                heading: "Reset your password",
                subheading: "Let's get you back into Swapster.",
                bodyHtml: body,
                footerNote: "You're receiving this because a password reset was requested for your Swapster account.");
        }


        private static string Layout(
            string title,
            string preheader,
            string emoji,
            string heading,
            string subheading,
            string bodyHtml,
            string footerNote)
        {
            int year = DateTime.UtcNow.Year;

            return $@"<!DOCTYPE html>
<html lang=""en"">
<head>
<meta charset=""UTF-8"" />
<meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
<title>{title}</title>
</head>
<body style=""margin:0;padding:0;background-color:#f6f8ff;font-family:'Segoe UI',Arial,Helvetica,sans-serif;color:#111827;"">

<!-- Preheader (shows in inbox preview) -->
<div style=""display:none;max-height:0;overflow:hidden;opacity:0;"">
    {preheader}
</div>

<table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" border=""0"" style=""background-color:#f6f8ff;"">
<tr>
<td align=""center"" style=""padding:32px 14px;"">

    <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" border=""0"" style=""max-width:600px;background-color:#ffffff;border-radius:24px;overflow:hidden;border:1px solid #eceef6;"">

        <!-- ================= HEADER ================= -->
        <tr>
            <td align=""center"" bgcolor=""{Brand}"" style=""background-color:{Brand};background-image:linear-gradient(135deg,#6674ff 0%,#7580f2 58%,#d9573b 135%);padding:44px 30px 40px;"">

                <div style=""font-size:30px;font-weight:800;letter-spacing:-0.5px;color:#ffffff;"">
                    Swap<span style=""color:#ffd8cf;"">ster</span>
                </div>

                <div style=""font-size:52px;line-height:1;margin:26px 0 14px;"">{emoji}</div>

                <h1 style=""margin:0;font-size:28px;line-height:1.3;font-weight:800;color:#ffffff;"">
                    {heading}
                </h1>

                <p style=""margin:12px 0 0;font-size:15px;line-height:1.6;color:rgba(255,255,255,0.90);"">
                    {subheading}
                </p>
            </td>
        </tr>

        <!-- ================= BODY ================= -->
        <tr>
            <td style=""padding:38px 38px 10px;"">
                {bodyHtml}
            </td>
        </tr>

        <!-- ================= FOOTER ================= -->
        <tr>
            <td style=""padding:22px 38px 28px;border-top:1px solid #eceef6;background-color:#fafbff;"">
                <p style=""margin:0 0 8px;font-size:12px;line-height:1.6;color:#9ca3af;text-align:center;"">
                    {footerNote}
                </p>
                <p style=""margin:0;font-size:12px;color:#9ca3af;text-align:center;"">
                    &copy; {year} <span style=""font-weight:700;color:{Brand};"">Swap</span><span style=""font-weight:700;color:{Accent};"">ster</span> &middot; Skill exchange, not a paid course.
                </p>
            </td>
        </tr>

    </table>

</td>
</tr>
</table>

</body>
</html>";
        }

        // =====================================================
        // BUILDING BLOCKS
        // =====================================================

        private static string SafeName(string? username) =>
            WebUtility.HtmlEncode(
                string.IsNullOrWhiteSpace(username)
                    ? "there"
                    : username);

        private static string Paragraph(
            string html,
            string fontSize = "15px",
            string color = "#4b5563",
            string marginBottom = "26px") =>
            $@"<p style=""margin:0 0 {marginBottom};font-size:{fontSize};line-height:1.7;color:{color};"">{html}</p>";

        private static string Button(string link, string label) => $@"
                <table role=""presentation"" cellpadding=""0"" cellspacing=""0"" border=""0"" align=""center"" style=""margin:0 auto 14px;"">
                    <tr>
                        <td align=""center"" bgcolor=""{Brand}"" style=""border-radius:14px;background-color:{Brand};background-image:linear-gradient(110deg,#6674ff 0%,#6674ff 58%,#d9573b 100%);"">
                            <a href=""{link}"" target=""_blank""
                               style=""display:inline-block;padding:16px 38px;font-size:15px;font-weight:800;letter-spacing:0.4px;color:#ffffff;text-decoration:none;border-radius:14px;"">
                                {label}
                            </a>
                        </td>
                    </tr>
                </table>";

        private static string Note(string text) =>
            $@"<p style=""margin:0 0 32px;text-align:center;font-size:12px;color:#9ca3af;"">{text}</p>";

        private static string FallbackLink(string link) => $@"
                <p style=""margin:30px 0 6px;font-size:13px;line-height:1.6;color:#6b7280;"">
                    Button not working? Copy and paste this link into your browser:
                </p>
                <p style=""margin:0 0 28px;font-size:12px;line-height:1.6;word-break:break-all;"">
                    <a href=""{link}"" target=""_blank"" style=""color:{Brand};text-decoration:underline;"">{link}</a>
                </p>";

        private static string SignOff(string greeting) => $@"
                <p style=""margin:0 0 30px;font-size:15px;line-height:1.7;color:#374151;"">
                    {greeting}<br />
                    <strong style=""color:#111827;"">The Swapster Team</strong> &#128156;
                </p>";

        private static string Step(
            string number,
            string title,
            string text)
        {
            return $@"
                    <tr>
                        <td style=""padding:10px 24px;"">
                            <table role=""presentation"" cellpadding=""0"" cellspacing=""0"" border=""0"" width=""100%"">
                                <tr>
                                    <td width=""38"" valign=""top"">
                                        <div style=""width:30px;height:30px;line-height:30px;border-radius:50%;background-color:{Brand};color:#ffffff;font-size:14px;font-weight:800;text-align:center;"">{number}</div>
                                    </td>
                                    <td valign=""top"" style=""padding-left:6px;"">
                                        <div style=""font-size:15px;font-weight:700;color:#111827;"">{title}</div>
                                        <div style=""font-size:13px;line-height:1.5;color:#6b7280;margin-top:2px;"">{text}</div>
                                    </td>
                                </tr>
                            </table>
                        </td>
                    </tr>";
        }
    }
}
