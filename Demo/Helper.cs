using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using System.Net.Mail;
using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Demo;

public class Helper(IWebHostEnvironment en,
                    IHttpContextAccessor ct,
                    IConfiguration cf)
{
    // ------------------------------------------------------------------------
    // Photo Upload Helper Functions
    // ------------------------------------------------------------------------

    public string ValidatePhoto(IFormFile f)
    {
        var reType = new Regex(@"^image\/(jpeg|png)$", RegexOptions.IgnoreCase);
        var reName = new Regex(@"^.+\.(jpeg|jpg|png)$", RegexOptions.IgnoreCase);

        if (!reType.IsMatch(f.ContentType) || !reName.IsMatch(f.FileName))
        {
            return "Only JPG and PNG photo is allowed.";
        }
        else if (f.Length > 1 * 1024 * 1024)
        {
            return "Photo size cannot more than 1MB.";
        }

        return "";
    }

    public string SavePhoto(IFormFile f, string folder, int width = 200, int height = 200)
    {
        var file = Guid.NewGuid().ToString("n") + ".jpg";
        var path = Path.Combine(en.WebRootPath, folder, file);

        var options = new ResizeOptions
        {
            Size = new(width, height),
            Mode = ResizeMode.Crop,
        };

        using var stream = f.OpenReadStream();
        using var img = Image.Load(stream);
        img.Mutate(x => x.Resize(options));
        img.Save(path);

        return file;
    }

    public void DeletePhoto(string file, string folder)
    {
        file = Path.GetFileName(file);
        var path = Path.Combine(en.WebRootPath, folder, file);
        File.Delete(path);
    }



    // ------------------------------------------------------------------------
    // Security Helper Functions
    // ------------------------------------------------------------------------

    private readonly PasswordHasher<object> ph = new();

    public string HashPassword(string password)
    {
        return ph.HashPassword(0, password);
    }

    public bool VerifyPassword(string hash, string password)
    {
        return ph.VerifyHashedPassword(0, hash, password)
               == PasswordVerificationResult.Success;
    }

    public async Task SignIn(string email, string role, bool rememberMe)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.Name, email),
            new(ClaimTypes.Role, role),
        ];

        ClaimsIdentity identity = new(claims, "Cookies");

        ClaimsPrincipal principal = new(identity);

        AuthenticationProperties properties = new()
        {
            IsPersistent = rememberMe,
        };

        await ct.HttpContext!.SignInAsync(principal, properties);
    }

    public async Task SignOut()
    {
        await ct.HttpContext!.SignOutAsync();
    }

    public string RandomPassword()
    {
        string s = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        return Random.Shared.GetString(s, 10);
    }



    // ------------------------------------------------------------------------
    // Email Helper Functions
    // ------------------------------------------------------------------------

    public void SendEmail(MailMessage mail)
    {
        string user = cf["Smtp:User"] ?? "";
        string pass = cf["Smtp:Pass"] ?? "";
        string name = cf["Smtp:Name"] ?? "";
        string host = cf["Smtp:Host"] ?? "";
        int port = cf.GetValue<int>("Smtp:Port");

        mail.From = new MailAddress(user, name);

        using var smtp = new SmtpClient
        {
            Host = host,
            Port = port,
            EnableSsl = true,
            Credentials = new NetworkCredential(user, pass),
            Timeout = 15000, // 15 seconds
        };

        smtp.Send(mail);
    }

    // Email the member that their booking is cancelled. Returns false if the email could not be sent.
    // Needs the booking's User, Payment and BookingSlots (with TimeSlot and Facility).
    public bool SendCancelEmail(Booking b, string cancelledBy)
    {
        try
        {
            var refund = b.Payment?.Status == "Paid"
                ? $"<p>RM {b.Payment.Amount:F2} will be refunded to your card.</p>"
                : "";

            using var mail = new MailMessage();
            mail.To.Add(new MailAddress(b.User.Email, b.User.Name));
            mail.Subject = $"Booking {b.Id} cancelled";
            mail.IsBodyHtml = true;
            mail.Body = $@"
                <p>Dear {WebUtility.HtmlEncode(b.User.Name)},</p>
                <p>Your booking has been cancelled.</p>
                <p>Cancelled by: {cancelledBy}</p>
                {BookingTable(b)}
                {refund}
                <p>From, Campus Sports Facility Reservation System</p>
            ";

            SendEmail(mail);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // Email the member that their refund is done. Returns false if the email could not be sent.
    // viaStripe: true for Refund via Stripe, false for Mark Refunded.
    // Needs the booking's User, Payment and BookingSlots (with TimeSlot and Facility).
    public bool SendRefundEmail(Booking b, bool viaStripe)
    {
        try
        {
            var amount = $"RM {b.Payment?.Amount ?? b.Price:F2}";

            var message = viaStripe
                ? $"Your refund of {amount} has been sent to your card. It may take 5 to 10 days to appear."
                : $"Your refund of {amount} has been processed.";

            using var mail = new MailMessage();
            mail.To.Add(new MailAddress(b.User.Email, b.User.Name));
            mail.Subject = $"Refund for booking {b.Id}";
            mail.IsBodyHtml = true;
            mail.Body = $@"
                <p>Dear {WebUtility.HtmlEncode(b.User.Name)},</p>
                <p>{message}</p>
                {BookingTable(b)}
                <p>From, Campus Sports Facility Reservation System</p>
            ";

            SendEmail(mail);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // HTML table of a booking's details, each slot's price and the total, for emails
    private string BookingTable(Booking b)
    {
        var slots = b.BookingSlots.OrderBy(bs => bs.TimeSlot.StartTime).ToList();
        var first = slots[0].TimeSlot;

        // One table row: bold label on a grey background, HTML-encoded value
        string Row(string label, string value) =>
            $"<tr><td style='border: 1px solid #ccc; padding: 8px; background: #f2f2f2; font-weight: bold'>{label}</td>" +
            $"<td style='border: 1px solid #ccc; padding: 8px'>{WebUtility.HtmlEncode(value)}</td></tr>";

        var rows = Row("Booking ID", b.Id.ToString()) +
                   Row("Facility", first.Facility.Name) +
                   Row("Date", first.Date.ToString("dd MMM yyyy (ddd)"));

        foreach (var bs in slots)
        {
            rows += Row($"{bs.TimeSlot.StartTime:HH:mm} - {bs.TimeSlot.EndTime:HH:mm}", $"RM {bs.Price:F2}");
        }

        rows += Row("Total", $"RM {b.Price:F2}");

        return $"<table style='border-collapse: collapse'>{rows}</table>";
    }



    // ------------------------------------------------------------------------
    // DateTime Helper Functions
    // ------------------------------------------------------------------------

    // Return January (1) to December (12)
    public SelectList GetMonthList()
    {
        var list = new List<object>();

        for (int n = 1; n <= 12; n++)
        {
            list.Add(new
            {
                Id = n,
                Name = new DateTime(1, n, 1).ToString("MMMM"),
            });
        }

        return new SelectList(list, "Id", "Name");
    }

    // Return min to max years
    public SelectList GetYearList(int min, int max, bool reverse = false)
    {
        var list = new List<int>();

        for (int n = min; n <= max; n++)
        {
            list.Add(n);
        }

        if (reverse) list.Reverse();

        return new SelectList(list);
    }



    // ------------------------------------------------------------------------
    // Shopping Cart Helper Functions
    // ------------------------------------------------------------------------

    public Dictionary<string, int> GetCart()
    {
        return ct.HttpContext!.Session.Get<Dictionary<string, int>>("Cart") ?? [];
    }

    public void SetCart(Dictionary<string, int>? dict = null)
    {
        if (dict == null)
        {
            ct.HttpContext!.Session.Remove("Cart");
        }
        else
        {
            ct.HttpContext!.Session.Set("Cart", dict);
        }
    }
}
