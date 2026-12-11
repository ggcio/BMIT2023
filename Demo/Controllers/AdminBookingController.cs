using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stripe.Checkout;
using X.PagedList.Extensions;

namespace Demo.Controllers;

[Authorize(Roles = "admin,superAdmin")]
public class AdminBookingController(DB db, Helper hp, IConfiguration cf) : Controller
{
    // GET: AdminBooking/Index?status=&page=
    public IActionResult Index(string? status, int page = 1)
    {
        // (1) Filtering ------------------------
        string[] statuses = ["Pending", "Confirmed", "Cancelled"];
        ViewBag.Status = status = statuses.Contains(status) ? status : "All";

        var filtered = db.Bookings
                         .Include(b => b.User)
                         .Include(b => b.BookingSlots)
                         .ThenInclude(bs => bs.TimeSlot)
                         .ThenInclude(s => s.Facility)
                         .Where(b => status == "All" || b.Status == status);

        // (2) Sorting: newest first ------------
        var sorted = filtered.OrderByDescending(b => b.Id);

        // (3) Paging ---------------------------
        if (page < 1)
        {
            return RedirectToAction(null, new { status, page = 1 });
        }

        var m = sorted.ToPagedList(page, 10);

        if (page > m.PageCount && m.PageCount > 0)
        {
            return RedirectToAction(null, new { status, page = m.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_Index", m);
        }

        return View(m);
    }

    // GET: AdminBooking/Detail/{id}
    public IActionResult Detail(int id)
    {
        var m = db.Bookings
                  .Include(b => b.User)
                  .Include(b => b.BookingSlots)
                  .ThenInclude(bs => bs.TimeSlot)
                  .ThenInclude(s => s.Facility)
                  .Include(b => b.Payment)
                  .FirstOrDefault(b => b.Id == id);

        if (m == null)
        {
            TempData["Info"] = "Booking not found.";
            return RedirectToAction("Index");
        }

        return View(m);
    }

    // GET: AdminBooking/CheckIn
    public IActionResult CheckIn()
    {
        LoadTodayLists();
        return View();
    }

    // POST: AdminBooking/CheckIn
    [HttpPost]
    public IActionResult CheckIn(CheckInVM vm)
    {
        if (!ModelState.IsValid)
        {
            LoadTodayLists();
            return View(vm);
        }

        var b = db.Bookings
                  .Include(b => b.User)
                  .Include(b => b.BookingSlots)
                  .ThenInclude(bs => bs.TimeSlot)
                  .ThenInclude(s => s.Facility)
                  .FirstOrDefault(b => b.Id == vm.BookingId);

        ViewBag.Result = DoCheckIn(b);
        ViewBag.Booking = b;

        LoadTodayLists();

        // Clear the input so the next ID can be entered
        ModelState.Clear();
        return View(new CheckInVM());
    }

    // POST: AdminBooking/CheckInById/{id} (the Check In button in the Ready list)
    [HttpPost]
    public IActionResult CheckInById(int id)
    {
        var b = db.Bookings
                  .Include(b => b.BookingSlots)
                  .ThenInclude(bs => bs.TimeSlot)
                  .FirstOrDefault(b => b.Id == id);

        TempData["Info"] = DoCheckIn(b);
        return RedirectToAction("CheckIn");
    }

    // Check in the booking if allowed, and return the result message
    private string DoCheckIn(Booking? b)
    {
        if (b == null)
        {
            return "Booking not found.";
        }
        else if (b.Status != "Confirmed")
        {
            return $"Not valid: this booking is {b.Status}.";
        }
        else if (b.CheckedInAt != null)
        {
            return $"Already used: checked in at {b.CheckedInAt:dd MMM yyyy HH:mm}.";
        }
        // All of a booking's slots are on the same day: compare with its first slot's date
        else if (b.BookingSlots.OrderBy(bs => bs.TimeSlot.StartTime).First().TimeSlot.Date != DateTime.Today.ToDateOnly())
        {
            return $"Wrong date: this booking is for {b.BookingSlots.OrderBy(bs => bs.TimeSlot.StartTime).First().TimeSlot.Date:dd MMM yyyy}.";
        }

        b.CheckedInAt = DateTime.Now;
        db.SaveChanges();

        return "Valid: checked in.";
    }

    // Today's Confirmed bookings: not checked in yet, and already checked in
    private void LoadTodayLists()
    {
        var today = DateTime.Today.ToDateOnly();

        var todays = db.Bookings
                       .Include(b => b.User)
                       .Include(b => b.BookingSlots)
                       .ThenInclude(bs => bs.TimeSlot)
                       .ThenInclude(s => s.Facility)
                       .Where(b => b.Status == "Confirmed" && b.BookingSlots.Any(bs => bs.TimeSlot.Date == today))
                       .OrderBy(b => b.BookingSlots.Min(bs => bs.TimeSlot.StartTime))
                       .ToList();

        ViewBag.Ready = todays.Where(b => b.CheckedInAt == null).ToList();
        ViewBag.CheckedIn = todays.Where(b => b.CheckedInAt != null).ToList();
    }

    // GET: AdminBooking/Charts (moved to the Reports page)
    public IActionResult Charts()
    {
        return RedirectToAction("Index", "Report");
    }

    // POST: AdminBooking/Cancel/{id}
    [HttpPost]
    public IActionResult Cancel(int id)
    {
        var b = db.Bookings
                  .Include(b => b.User)
                  .Include(b => b.BookingSlots)
                  .ThenInclude(bs => bs.TimeSlot)
                  .ThenInclude(s => s.Facility)
                  .Include(b => b.Payment)
                  .FirstOrDefault(b => b.Id == id);

        if (b == null)
        {
            TempData["Info"] = "Booking not found.";
        }
        else if ((b.Status == "Pending" || b.Status == "Confirmed") && b.CheckedInAt == null)
        {
            b.Status = "Cancelled";
            b.HoldExpiresAt = null;

            // The member paid, so an admin must refund outside the system
            if (b.Payment?.Status == "Paid")
            {
                b.RefundStatus = "RefundDue";
            }
            db.SaveChanges();

            TempData["Info"] = "Booking cancelled.";

            if (!hp.SendCancelEmail(b, "an admin"))
            {
                TempData["Info"] += " The email could not be sent.";
            }
        }
        else
        {
            TempData["Info"] = "This booking cannot be cancelled.";
        }

        return RedirectToAction("Detail", new { id });
    }

    // POST: AdminBooking/RefundStripe/{id}
    [HttpPost]
    public IActionResult RefundStripe(int id)
    {
        var b = db.Bookings
                  .Include(b => b.User)
                  .Include(b => b.BookingSlots)
                  .ThenInclude(bs => bs.TimeSlot)
                  .ThenInclude(s => s.Facility)
                  .Include(b => b.Payment)
                  .FirstOrDefault(b => b.Id == id);

        if (b == null)
        {
            TempData["Info"] = "Booking not found.";
        }
        else if (b.RefundStatus != "RefundDue" || b.Payment?.Status != "Paid")
        {
            TempData["Info"] = "No refund is due for this booking.";
        }
        else
        {
            try
            {
                // Find the payment through its Checkout session, then refund all of it
                var client = new Stripe.StripeClient(cf["Stripe:SecretKey"]);
                var session = new SessionService(client).Get(b.Payment.StripeReference);

                if (session.ClientReferenceId != b.Id.ToString())
                {
                    TempData["Info"] = "The Stripe payment does not belong to this booking.";
                }
                else
                {
                    new Stripe.RefundService(client).Create(new Stripe.RefundCreateOptions
                    {
                        PaymentIntent = session.PaymentIntentId,
                    });

                    b.RefundStatus = "Refunded";
                    db.SaveChanges();

                    TempData["Info"] = "Refund sent to Stripe.";
                }
            }
            catch (Stripe.StripeException e) when (e.StripeError?.Code == "charge_already_refunded")
            {
                b.RefundStatus = "Refunded";
                db.SaveChanges();

                TempData["Info"] = "Stripe has already refunded this payment. Booking marked as refunded.";
            }
            catch (Stripe.StripeException e)
            {
                TempData["Info"] = System.Net.WebUtility.HtmlEncode(e.Message);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                TempData["Info"] = "Could not reach Stripe. Please try again.";
            }

            // It was RefundDue above, so this request refunded it
            if (b.RefundStatus == "Refunded" && !hp.SendRefundEmail(b, true))
            {
                TempData["Info"] += " The email could not be sent.";
            }
        }

        return RedirectToAction("Detail", new { id });
    }

    // POST: AdminBooking/Refunded/{id}
    [HttpPost]
    public IActionResult Refunded(int id)
    {
        var b = db.Bookings
                  .Include(b => b.User)
                  .Include(b => b.BookingSlots)
                  .ThenInclude(bs => bs.TimeSlot)
                  .ThenInclude(s => s.Facility)
                  .Include(b => b.Payment)
                  .FirstOrDefault(b => b.Id == id);

        if (b == null)
        {
            TempData["Info"] = "Booking not found.";
        }
        else if (b.RefundStatus == "RefundDue")
        {
            b.RefundStatus = "Refunded";
            db.SaveChanges();

            TempData["Info"] = "Refund marked as paid.";

            if (!hp.SendRefundEmail(b, false))
            {
                TempData["Info"] += " The email could not be sent.";
            }
        }
        else
        {
            TempData["Info"] = "No refund is due for this booking.";
        }

        return RedirectToAction("Detail", new { id });
    }
}
