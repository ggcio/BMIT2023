using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using Stripe.Checkout;
using System.Net.Mail;

namespace Demo.Controllers;

public class BookingController(DB db, IConfiguration cf, Helper hp) : Controller
{
    // Active bookings = Confirmed + Pending still within the 15-minute hold
    private int ActiveCount(int slotId)
    {
        return db.BookingSlots.Count(bs => bs.TimeSlotId == slotId &&
                                           (bs.Booking.Status == "Confirmed" ||
                                            (bs.Booking.Status == "Pending" && bs.Booking.HoldExpiresAt > DateTime.Now)));
    }

    // Return error message, or "" if the slot can be booked
    private string SlotError(TimeSlot? slot)
    {
        var today = DateTime.Today.ToDateOnly();

        if (slot == null)
        {
            return "Time slot not found.";
        }
        else if (slot.Date.ToDateTime(slot.StartTime) <= DateTime.Now)
        {
            return "Time slot has already started.";
        }
        else if (slot.Date < today || slot.Date > today.AddDays(6))
        {
            return "Booking is only allowed up to 7 days ahead.";
        }
        else if (slot.IsBlocked)
        {
            return "Time slot is not available.";
        }
        else if (ActiveCount(slot.Id) >= slot.Facility.Capacity)
        {
            return "Time slot is full.";
        }

        return "";
    }

    // Check 1 to 3 slot ids, all or nothing. Returns "" and the slots in time order,
    // or an error message.
    private string CheckSlots(string? slotIds, out List<TimeSlot> slots)
    {
        slots = [];

        var ids = ParseSlotIds(slotIds);

        if (ids == null)
        {
            return "Please choose 1 to 3 slots.";
        }

        if (ids.Distinct().Count() != ids.Count)
        {
            return "Each slot can be chosen only once.";
        }

        slots = db.TimeSlots
                  .Include(s => s.Facility)
                  .ThenInclude(f => f.Category)
                  .Include(s => s.Facility)
                  .ThenInclude(f => f.Photos)
                  .Where(s => ids.Contains(s.Id))
                  .OrderBy(s => s.StartTime)
                  .ToList();

        if (slots.Count != ids.Count)
        {
            return "Time slot not found.";
        }

        var first = slots[0];

        if (slots.Any(s => s.FacilityId != first.FacilityId || s.Date != first.Date))
        {
            return "Slots must be at the same facility on the same day.";
        }

        // Each slot starts when the previous one ends
        for (int i = 1; i < slots.Count; i++)
        {
            if (slots[i].StartTime != slots[i - 1].EndTime)
            {
                return "Slots must be back to back.";
            }
        }

        // Each slot must still be bookable: not started, within 7 days, not full
        foreach (var s in slots)
        {
            if (SlotError(s) != "")
            {
                return $"{s.StartTime:HH:mm} is no longer available.";
            }
        }

        return "";
    }

    // "12,13,14" -> [12, 13, 14]; null unless it is 1 to 3 numbers separated by commas
    private static List<int>? ParseSlotIds(string? slotIds)
    {
        if (slotIds == null || !System.Text.RegularExpressions.Regex.IsMatch(slotIds, @"^\d+(,\d+){0,2}$"))
        {
            return null;
        }

        var ids = new List<int>();
        foreach (var part in slotIds.Split(','))
        {
            if (!int.TryParse(part, out var id)) return null;   // too large for an int
            ids.Add(id);
        }

        return ids;
    }

    // The member's active booking that already holds any of these slots, if any
    private Booking? GetOwnBooking(string? slotIds)
    {
        var ids = ParseSlotIds(slotIds) ?? [];
        return ids.Select(id => GetOwnBooking(id)).FirstOrDefault(b => b != null);
    }

    private decimal GetPrice(TimeSlot slot, User user)
    {
        if (user.Role == UserRole.student) return 0;

        return slot.Facility.HourlyRate + (slot.IsPeak ? slot.Facility.PeakSurcharge : 0);
    }

    // Return the booking only if it belongs to the logged-in member
    private Booking? GetBooking(int id)
    {
        return db.Bookings
                 .Include(b => b.BookingSlots)
                 .ThenInclude(bs => bs.TimeSlot)
                 .ThenInclude(s => s.Facility)
                 .Include(b => b.Payment)
                 .FirstOrDefault(b => b.Id == id &&
                                      b.MemberEmail == User.Identity!.Name);
    }

    // The logged-in member's Confirmed or still-held Pending booking for this slot
    private Booking? GetOwnBooking(int slotId)
    {
        return db.Bookings
                 .FirstOrDefault(b => b.BookingSlots.Any(bs => bs.TimeSlotId == slotId) &&
                                      b.MemberEmail == User.Identity!.Name &&
                                      (b.Status == "Confirmed" ||
                                       (b.Status == "Pending" && b.HoldExpiresAt > DateTime.Now)));
    }

    private string OwnBookingMessage(Booking b)
    {
        return b.Status == "Pending"
            ? "You already have a pending booking for this slot. Please complete payment."
            : "You have already booked this slot.";
    }

    private SessionService GetSessionService()
    {
        return new SessionService(new Stripe.StripeClient(cf["Stripe:SecretKey"]));
    }

    // QR code image (PNG) that holds the booking id
    private byte[] MakeQr(int id)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(id.ToString(), QRCodeGenerator.ECCLevel.Q);
        using var qr = new PngByteQRCode(data);
        return qr.GetGraphic(10);
    }

    private void SendReceipt(int id)
    {
        var b = db.Bookings
                  .Include(b => b.BookingSlots)
                  .ThenInclude(bs => bs.TimeSlot)
                  .ThenInclude(s => s.Facility)
                  .Include(b => b.User)
                  .Include(b => b.Payment)
                  .First(b => b.Id == id);
        var user = b.User;

        var mail = new MailMessage();
        mail.To.Add(new MailAddress(user.Email, user.Name));
        mail.Subject = $"Booking Receipt #{b.Id}";
        mail.IsBodyHtml = true;

        // QR code as an inline attachment, shown by <img src='cid:qr'>
        var att = new Attachment(new MemoryStream(MakeQr(b.Id)), "qr.png", "image/png");
        att.ContentId = "qr";
        att.ContentDisposition!.Inline = true;
        mail.Attachments.Add(att);

        mail.Body = ReceiptBody(b);

        try
        {
            hp.SendEmail(mail);
        }
        catch
        {
            TempData["Info"] = "Booking confirmed, but the receipt email could not be sent.";
        }
    }

    // Receipt email body: booking details, each slot's time and price, then the QR code (cid:qr).
    // Needs the booking's User, Payment and BookingSlots (with TimeSlot and Facility).
    private string ReceiptBody(Booking b)
    {
        var slots = b.BookingSlots.OrderBy(bs => bs.TimeSlot.StartTime).ToList();
        var first = slots[0].TimeSlot;
        var last  = slots[^1].TimeSlot;

        var price = b.Price == 0 ? "Free (Student)" : $"RM {b.Price:F2}";

        // One table row: bold label on a grey background, HTML-encoded value
        string Row(string label, string value) =>
            $"<tr><td style='border: 1px solid #ccc; padding: 8px; background: #f2f2f2; font-weight: bold'>{label}</td>" +
            $"<td style='border: 1px solid #ccc; padding: 8px'>{System.Net.WebUtility.HtmlEncode(value)}</td></tr>";

        var rows = Row("Booking ID", b.Id.ToString()) +
                   Row("Facility", first.Facility.Name) +
                   Row("Location", first.Facility.Location) +
                   Row("Date", first.Date.ToString("dd MMM yyyy (ddd)")) +
                   Row("Time", $"{first.StartTime:HH:mm} - {last.EndTime:HH:mm}") +
                   Row("Slots", slots.Count.ToString()) +
                   Row("Price", price);

        if (b.Payment?.PaidAt != null)
        {
            rows += Row("Paid At", b.Payment.PaidAt.Value.ToString("dd MMM yyyy HH:mm"));
        }

        // Small table: each slot's time and price
        var slotRows = string.Join("", slots.Select(bs =>
            $"<tr><td style='border: 1px solid #ccc; padding: 4px 8px'>{bs.TimeSlot.StartTime:HH:mm} - {bs.TimeSlot.EndTime:HH:mm}</td>" +
            $"<td style='border: 1px solid #ccc; padding: 4px 8px'>{System.Net.WebUtility.HtmlEncode(bs.Price == 0 ? "Free" : $"RM {bs.Price:F2}")}</td></tr>"));

        return $@"
            <p>Dear {System.Net.WebUtility.HtmlEncode(b.User.Name)},</p>
            <p>Your booking is confirmed.</p>
            <table style='border-collapse: collapse'>{rows}</table>
            <p>Slots:</p>
            <table style='border-collapse: collapse'>{slotRows}</table>
            <p>Show this QR code at check-in:</p>
            <img src='cid:qr' style='width: 200px; height: 200px'>
            <p>From, Campus Sports Facility Reservation System</p>
        ";
    }

    // Summary page data: the slots, each slot's price, the total
    private void SetSummary(List<TimeSlot> slots, User user)
    {
        var prices = slots.Select(s => GetPrice(s, user)).ToList();

        ViewBag.Slots = slots;
        ViewBag.Prices = prices;
        ViewBag.Total = prices.Sum();
        ViewBag.IsStudent = user.Role == UserRole.student;
    }

    // GET: Booking/Create?slotIds=12,13,14 (the old ?slotId=12 still works as one slot)
    [Authorize(Roles = "student,public")]
    public async Task<IActionResult> Create(string? slotIds, int? slotId)
    {
        // A blocked account cannot book (it may still be logged in from before it was blocked)
        if (db.Users.Find(User.Identity!.Name)?.IsBlocked == true)
        {
            await hp.SignOut();
            TempData["Info"] = "Your account is blocked. Please contact an administrator.";
            return Redirect("/Account/Login");
        }

        slotIds ??= slotId?.ToString();

        var own = GetOwnBooking(slotIds);

        if (own != null)
        {
            TempData["Info"] = OwnBookingMessage(own);
            return RedirectToAction("Confirmation", new { own.Id });
        }

        var error = CheckSlots(slotIds, out var slots);

        if (error != "")
        {
            TempData["Info"] = error;
            return Redirect("/");
        }

        var user = db.Users.Find(User.Identity!.Name);

        // The account was deleted while still logged in
        if (user == null)
        {
            await hp.SignOut();
            TempData["Info"] = "Your account could not be found. Please log in again.";
            return Redirect("/Account/Login");
        }

        SetSummary(slots, user);

        // Slot ids in time order
        return View(new BookingVM { SlotIds = string.Join(",", slots.Select(s => s.Id)) });
    }

    // POST: Booking/Create
    [Authorize(Roles = "student,public")]
    [HttpPost]
    public async Task<IActionResult> Create(BookingVM vm)
    {
        // A blocked account cannot book (it may still be logged in from before it was blocked)
        if (db.Users.Find(User.Identity!.Name)?.IsBlocked == true)
        {
            await hp.SignOut();
            TempData["Info"] = "Your account is blocked. Please contact an administrator.";
            return Redirect("/Account/Login");
        }

        var own = GetOwnBooking(vm.SlotIds);

        if (own != null)
        {
            TempData["Info"] = OwnBookingMessage(own);
            return RedirectToAction("Confirmation", new { own.Id });
        }

        // Re-check every slot, one may have become full since the page was loaded
        var error = CheckSlots(vm.SlotIds, out var slots);

        if (error != "")
        {
            TempData["Info"] = error;
            return Redirect("/");
        }

        var user = db.Users.Find(User.Identity!.Name);

        // The account was deleted while still logged in
        if (user == null)
        {
            await hp.SignOut();
            TempData["Info"] = "Your account could not be found. Please log in again.";
            return Redirect("/Account/Login");
        }

        bool isStudent = user.Role == UserRole.student;

        // The member must agree to the terms (a bool always has a value, so [Required] alone cannot check this)
        if (!vm.AgreeTerms)
        {
            ModelState.AddModelError("AgreeTerms", "Please agree to the terms and conditions.");

            SetSummary(slots, user);
            return View(vm);
        }

        // One booking with one BookingSlot per slot; each slot keeps its own price,
        // Booking.Price is the total (students pay 0)
        var bookingSlots = slots.Select(s => new BookingSlot { TimeSlotId = s.Id, Price = GetPrice(s, user) }).ToList();

        var booking = new Booking
        {
            Price = bookingSlots.Sum(bs => bs.Price),
            Status = isStudent ? "Confirmed" : "Pending",
            HoldExpiresAt = isStudent ? null : DateTime.Now.AddMinutes(15),
            MemberEmail = user.Email,
            BookingSlots = bookingSlots,
        };
        db.Bookings.Add(booking);
        db.SaveChanges();

        if (isStudent)
        {
            TempData["Info"] = "Booking confirmed.";
            SendReceipt(booking.Id);
            return RedirectToAction("Confirmation", new { booking.Id });
        }

        return RedirectToAction("Pay", new { booking.Id });
    }

    // GET: Booking/Pay/{id}
    [Authorize(Roles = "student,public")]
    public IActionResult Pay(int id)
    {
        var booking = GetBooking(id);

        if (booking == null)
        {
            TempData["Info"] = "Booking not found.";
            return Redirect("/");
        }

        if (booking.Status != "Pending")
        {
            TempData["Info"] = "This booking is not waiting for payment.";
            return RedirectToAction("Confirmation", new { id });
        }

        if (booking.HoldExpiresAt <= DateTime.Now)
        {
            booking.Status = "Cancelled";
            db.SaveChanges();

            TempData["Info"] = "Your hold expired. Please book again.";
            return RedirectToAction("Confirmation", new { id });
        }

        var site = $"{Request.Scheme}://{Request.Host}";

        // One line item per slot, in time order, at that slot's own price (they add up to Booking.Price)
        var lineItems = booking.BookingSlots
                               .OrderBy(bs => bs.TimeSlot.StartTime)
                               .Select(bs => new SessionLineItemOptions
                               {
                                   Quantity = 1,
                                   PriceData = new SessionLineItemPriceDataOptions
                                   {
                                       Currency = "myr",
                                       UnitAmount = (long)(bs.Price * 100),
                                       ProductData = new SessionLineItemPriceDataProductDataOptions
                                       {
                                           Name = $"{bs.TimeSlot.Facility.Name} {bs.TimeSlot.Date:dd MMM} {bs.TimeSlot.StartTime:HH:mm}–{bs.TimeSlot.EndTime:HH:mm}",
                                       },
                                   },
                               })
                               .ToList();

        var options = new SessionCreateOptions
        {
            Mode = "payment",
            ClientReferenceId = booking.Id.ToString(),
            LineItems = lineItems,
            // {CHECKOUT_SESSION_ID} is filled in by Stripe
            SuccessUrl = site + "/Booking/Success?session_id={CHECKOUT_SESSION_ID}",
            CancelUrl = site + $"/Booking/Cancel/{booking.Id}",
        };

        Session session;

        try
        {
            session = GetSessionService().Create(options);
        }
        catch (Exception e) when (e is Stripe.StripeException or HttpRequestException or TaskCanceledException)
        {
            // Stripe error, no network or timeout: nothing is saved
            TempData["Info"] = "Payment could not be started. Please try again.";
            return RedirectToAction("Confirmation", new { id });
        }

        if (booking.Payment == null)
        {
            booking.Payment = new Payment();
        }
        booking.Payment.Amount = booking.Price;
        booking.Payment.StripeReference = session.Id;
        booking.Payment.Status = "Pending";
        db.SaveChanges();

        return Redirect(session.Url);
    }

    // GET: Booking/Success?session_id=
    [Authorize(Roles = "student,public")]
    public IActionResult Success(string? session_id)
    {
        Session session;

        if (string.IsNullOrWhiteSpace(session_id))
        {
            TempData["Info"] = "Payment could not be verified.";
            return Redirect("/");
        }

        try
        {
            session = GetSessionService().Get(session_id);
        }
        catch (Exception e) when (e is Stripe.StripeException or HttpRequestException or TaskCanceledException)
        {
            TempData["Info"] = "Payment could not be verified.";
            return Redirect("/");
        }

        var booking = GetBooking(int.Parse(session.ClientReferenceId));

        if (booking == null)
        {
            TempData["Info"] = "Booking not found.";
            return Redirect("/");
        }

        // Already handled (e.g. page refreshed)
        if (booking.Status == "Confirmed" || booking.Payment?.Status == "Paid")
        {
            return RedirectToAction("Confirmation", new { booking.Id });
        }

        if (session.PaymentStatus != "paid")
        {
            TempData["Info"] = "Payment not completed.";
            return RedirectToAction("Confirmation", new { booking.Id });
        }

        booking.Payment!.Status = "Paid";
        booking.Payment.StripeReference = session.Id; // the session that was paid (Pay may have been opened twice)
        booking.Payment.PaidAt = DateTime.Now;

        // Cancelled (hold expired or by an admin) before the payment arrived: never re-confirm
        if (booking.Status == "Cancelled")
        {
            booking.RefundStatus = "RefundDue";
            TempData["Info"] = "This booking was cancelled, so your payment will be refunded.";
        }
        // Paid after the hold expired and someone else took any of the slots
        // (the expired hold no longer counts, so ActiveCount only sees other bookings)
        else if (booking.HoldExpiresAt <= DateTime.Now &&
                 booking.BookingSlots.Any(bs => ActiveCount(bs.TimeSlotId) >= bs.TimeSlot.Facility.Capacity))
        {
            booking.Status = "Cancelled";
            booking.RefundStatus = "RefundDue";
            TempData["Info"] = "Payment received, but the slot is now full. A refund is due.";
        }
        else
        {
            booking.Status = "Confirmed";
            booking.HoldExpiresAt = null;
            TempData["Info"] = "Payment successful. Booking confirmed.";
        }
        db.SaveChanges();

        if (booking.Status == "Confirmed")
        {
            SendReceipt(booking.Id);
        }
        else
        {
            // Paid too late: the booking stays cancelled and a refund is due
            db.Entry(booking).Reference(b => b.User).Load();

            if (!hp.SendCancelEmail(booking, "the system (payment received after the booking was cancelled or its hold expired)"))
            {
                TempData["Info"] += " The email could not be sent.";
            }
        }

        return RedirectToAction("Confirmation", new { booking.Id });
    }

    // GET: Booking/Cancel/{id} (Stripe's return page when checkout is left)
    [Authorize(Roles = "student,public")]
    public IActionResult Cancel(int id)
    {
        var booking = GetBooking(id);

        if (booking == null)
        {
            TempData["Info"] = "Booking not found.";
            return Redirect("/");
        }

        TempData["Info"] = "Payment not completed.";
        return RedirectToAction("Confirmation", new { id });
    }

    // GET: Booking/QrCode/{id}
    [Authorize(Roles = "student,public")]
    public IActionResult QrCode(int id)
    {
        var booking = GetBooking(id);

        if (booking == null || booking.Status != "Confirmed")
        {
            return NotFound();
        }

        return File(MakeQr(booking.Id), "image/png");
    }

    // GET: Booking/Receipt/{id}
    [Authorize(Roles = "student,public")]
    public IActionResult Receipt(int id)
    {
        var booking = GetBooking(id);

        if (booking == null || booking.Status != "Confirmed")
        {
            TempData["Info"] = "Receipt is only available for confirmed bookings.";
            return Redirect("/History");
        }

        // Load the member and the category, EF links them to the booking
        db.Users.Find(booking.MemberEmail);
        db.Categories.Find(booking.BookingSlots[0].TimeSlot.Facility.CategoryId);

        return View(booking);
    }

    // GET: Booking/Confirmation/{id}
    [Authorize(Roles = "student,public")]
    public IActionResult Confirmation(int id)
    {
        var booking = GetBooking(id);

        if (booking == null)
        {
            TempData["Info"] = "Booking not found.";
            return Redirect("/");
        }

        return View(booking);
    }
}
