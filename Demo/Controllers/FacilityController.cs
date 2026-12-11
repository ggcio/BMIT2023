using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Net;
using X.PagedList.Extensions;

namespace Demo.Controllers;

[Authorize(Roles = "admin,superAdmin")]
public class FacilityController(DB db, Helper hp) : Controller
{
    // GET: Facility/Index
    public IActionResult Index(string? name, string? sort, string? dir, int page = 1)
    {
        // (1) Searching ------------------------
        ViewBag.Name = name = name?.Trim() ?? "";

        var searched = db.Facilities
                         .Include(f => f.Category)
                         .Where(f => f.Name.Contains(name));

        // (2) Sorting --------------------------
        string[] sorts = ["Id", "Name", "Category", "Location", "Capacity", "Rate"];
        ViewBag.Sort = sort = sorts.Contains(sort) ? sort : "Name";
        ViewBag.Dir = dir = dir == "des" ? "des" : "asc";

        Func<Facility, object> fn = sort switch
        {
            "Id"       => f => f.Id,
            "Category" => f => f.Category.Name,
            "Location" => f => f.Location,
            "Capacity" => f => f.Capacity,
            "Rate"     => f => f.HourlyRate,
            _          => f => f.Name,
        };

        var sorted = dir == "des" ? searched.OrderByDescending(fn) : searched.OrderBy(fn);

        // (3) Paging ---------------------------
        if (page < 1)
        {
            return RedirectToAction(null, new { name, sort, dir, page = 1 });
        }

        var m = sorted.ToPagedList(page, 10);

        if (page > m.PageCount && m.PageCount > 0)
        {
            return RedirectToAction(null, new { name, sort, dir, page = m.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_Index", m);
        }

        return View(m);
    }

    // GET: Facility/CheckName
    // True if no other facility has the same name (ignoring case)
    public bool CheckName(string name, int? id)
    {
        name = (name ?? "").Trim().ToLower();
        return !db.Facilities.Any(f => f.Name.ToLower() == name && f.Id != id);
    }

    // GET: Facility/Insert
    public IActionResult Insert()
    {
        ViewBag.CategoryList = new SelectList(db.Categories.OrderBy(c => c.Name), "Id", "Name");
        return View();
    }

    // POST: Facility/Insert
    [HttpPost]
    public IActionResult Insert(FacilityVM vm)
    {
        if (ModelState.IsValid("Name") && !CheckName(vm.Name, null))
        {
            ModelState.AddModelError("Name", "Duplicated Name.");
        }

        if (ModelState.IsValid("CategoryId") && !db.Categories.Any(c => c.Id == vm.CategoryId))
        {
            ModelState.AddModelError("CategoryId", "Invalid Category.");
        }

        // Peak range: same rules as TimeSlot/Batch, checked only when generating slots
        if (vm.GenerateSlots && ModelState.IsValid("PeakFrom") && ModelState.IsValid("PeakTo"))
        {
            if (vm.PeakFrom.HasValue != vm.PeakTo.HasValue)
            {
                ModelState.AddModelError("", "Enter both Peak From and Peak To, or leave both empty.");
            }
            else if (vm.PeakFrom.HasValue && vm.PeakTo.HasValue)
            {
                var from = vm.PeakFrom.Value;
                var to = vm.PeakTo.Value;

                if (from.Minute != 0 || from.Second != 0 || from.Hour < 8 || from.Hour > 19)
                {
                    ModelState.AddModelError("PeakFrom", "Peak From must be on the hour from 08:00 to 19:00.");
                }

                if (to.Minute != 0 || to.Second != 0 || to.Hour < 9 || to.Hour > 20)
                {
                    ModelState.AddModelError("PeakTo", "Peak To must be on the hour from 09:00 to 20:00.");
                }

                if (ModelState.IsValid("PeakFrom") && ModelState.IsValid("PeakTo") && to <= from)
                {
                    ModelState.AddModelError("PeakTo", "Peak To must be after Peak From.");
                }
            }
        }

        if (ModelState.IsValid)
        {
            var f = new Facility
            {
                Name = vm.Name.Trim(),
                Location = vm.Location.Trim(),
                Capacity = vm.Capacity,
                HourlyRate = vm.HourlyRate,
                PeakSurcharge = vm.PeakSurcharge,
                CategoryId = vm.CategoryId,
            };

            // Default slots: today to today + 29, 08:00 to 19:00, skipping hours already started today.
            // A new facility has no slots yet, so there are no duplicates to check.
            if (vm.GenerateSlots)
            {
                var today = DateTime.Today.ToDateOnly();
                var now = DateTime.Now.ToTimeOnly();

                for (int d = 0; d < 30; d++)
                {
                    var date = today.AddDays(d);

                    for (int hour = 8; hour <= 19; hour++)
                    {
                        var start = new TimeOnly(hour, 0);

                        if (date == today && start <= now)
                        {
                            continue;
                        }

                        f.TimeSlots.Add(new()
                        {
                            Date = date,
                            StartTime = start,
                            EndTime = start.AddHours(1),
                            IsPeak = vm.PeakFrom.HasValue && vm.PeakTo.HasValue &&
                                     vm.PeakFrom.Value <= start && start < vm.PeakTo.Value,
                        });
                    }
                }
            }

            // Saves the facility and its slots together
            db.Facilities.Add(f);
            db.SaveChanges();

            TempData["Info"] = vm.GenerateSlots
                ? $"Facility inserted. {f.TimeSlots.Count} time slots generated."
                : "Facility inserted.";
            return RedirectToAction("Index");
        }

        ViewBag.CategoryList = new SelectList(db.Categories.OrderBy(c => c.Name), "Id", "Name");
        return View(vm);
    }

    // GET: Facility/Update
    public IActionResult Update(int? id)
    {
        var f = db.Facilities.Find(id);

        if (f == null)
        {
            return RedirectToAction("Index");
        }

        var vm = new FacilityVM
        {
            Id = f.Id,
            Name = f.Name,
            Location = f.Location,
            Capacity = f.Capacity,
            HourlyRate = f.HourlyRate,
            PeakSurcharge = f.PeakSurcharge,
            CategoryId = f.CategoryId,
        };

        ViewBag.CategoryList = new SelectList(db.Categories.OrderBy(c => c.Name), "Id", "Name");
        ViewBag.Photos = db.FacilityPhotos.Where(p => p.FacilityId == f.Id).OrderBy(p => p.Id).ToList();
        return View(vm);
    }

    // POST: Facility/Update
    [HttpPost]
    public IActionResult Update(FacilityVM vm)
    {
        var f = db.Facilities.Find(vm.Id);

        if (f == null)
        {
            return RedirectToAction("Index");
        }

        if (ModelState.IsValid("Name") && !CheckName(vm.Name, vm.Id))
        {
            ModelState.AddModelError("Name", "Duplicated Name.");
        }

        if (ModelState.IsValid("CategoryId") && !db.Categories.Any(c => c.Id == vm.CategoryId))
        {
            ModelState.AddModelError("CategoryId", "Invalid Category.");
        }

        if (ModelState.IsValid)
        {
            f.Name = vm.Name.Trim();
            f.Location = vm.Location.Trim();
            f.Capacity = vm.Capacity;
            f.HourlyRate = vm.HourlyRate;
            f.PeakSurcharge = vm.PeakSurcharge;
            f.CategoryId = vm.CategoryId;
            db.SaveChanges();

            TempData["Info"] = "Facility updated.";
            return RedirectToAction("Index");
        }

        ViewBag.CategoryList = new SelectList(db.Categories.OrderBy(c => c.Name), "Id", "Name");
        ViewBag.Photos = db.FacilityPhotos.Where(p => p.FacilityId == f.Id).OrderBy(p => p.Id).ToList();
        return View(vm);
    }

    // POST: Facility/AddPhotos
    [HttpPost]
    public IActionResult AddPhotos(int? id, List<IFormFile> photos)
    {
        var f = db.Facilities.Find(id);

        if (f == null)
        {
            return RedirectToAction("Index");
        }

        int existing = db.FacilityPhotos.Count(p => p.FacilityId == f.Id);

        if (photos.Count == 0)
        {
            TempData["Info"] = "Please select at least one photo.";
            return RedirectToAction("Update", new { id = f.Id });
        }

        if (existing + photos.Count > 5)
        {
            TempData["Info"] = "A facility can have at most 5 photos.";
            return RedirectToAction("Update", new { id = f.Id });
        }

        // Check every file first, so nothing is saved if one is invalid
        foreach (var p in photos)
        {
            var err = hp.ValidatePhoto(p);
            if (err != "")
            {
                // Layout shows Info as raw HTML, so encode the user's file name
                TempData["Info"] = $"{WebUtility.HtmlEncode(p.FileName)}: {err}";
                return RedirectToAction("Update", new { id = f.Id });
            }
        }

        // Save every file first; if one fails (e.g. a fake image), remove the ones saved so far
        var saved = new List<string>();
        foreach (var p in photos)
        {
            try
            {
                saved.Add(hp.SavePhoto(p, "photos", 600, 400));
            }
            catch
            {
                foreach (var file in saved)
                {
                    hp.DeletePhoto(file, "photos");
                }

                TempData["Info"] = $"{WebUtility.HtmlEncode(p.FileName)}: Photo could not be processed.";
                return RedirectToAction("Update", new { id = f.Id });
            }
        }

        foreach (var file in saved)
        {
            db.FacilityPhotos.Add(new()
            {
                FileName = file,
                FacilityId = f.Id,
            });
        }
        db.SaveChanges();

        TempData["Info"] = $"{photos.Count} photo(s) added.";
        return RedirectToAction("Update", new { id = f.Id });
    }

    // POST: Facility/DeletePhoto
    [HttpPost]
    public IActionResult DeletePhoto(int? id)
    {
        var p = db.FacilityPhotos.Find(id);

        if (p == null)
        {
            return RedirectToAction("Index");
        }

        db.FacilityPhotos.Remove(p);
        db.SaveChanges();

        hp.DeletePhoto(p.FileName, "photos");

        TempData["Info"] = "Photo deleted.";
        return RedirectToAction("Update", new { id = p.FacilityId });
    }

    // POST: Facility/Delete
    [HttpPost]
    public IActionResult Delete(int? id)
    {
        var f = db.Facilities.Find(id);

        if (f != null)
        {
            if (db.BookingSlots.Any(bs => bs.TimeSlot.FacilityId == f.Id))
            {
                TempData["Info"] = "Cannot delete a facility that has bookings.";
            }
            else
            {
                // Read the file names first, the photo rows are removed with the facility
                var files = db.FacilityPhotos.Where(p => p.FacilityId == f.Id).Select(p => p.FileName).ToList();

                db.Facilities.Remove(f);
                db.SaveChanges();

                foreach (var file in files)
                {
                    hp.DeletePhoto(file, "photos");
                }

                TempData["Info"] = "Facility deleted.";
            }
        }

        // Go back to the referring page only if it is on this site, otherwise to Index
        var referer = Request.Headers.Referer.ToString();
        if (Uri.TryCreate(referer, UriKind.Absolute, out var uri) &&
            uri.Authority == Request.Host.Value &&
            Url.IsLocalUrl(uri.PathAndQuery))
        {
            return Redirect(uri.PathAndQuery);
        }

        return RedirectToAction("Index");
    }
}
