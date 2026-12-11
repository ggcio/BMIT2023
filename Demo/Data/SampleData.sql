-- Sample data for the Campus Sports Facility Reservation System
-- Re-runnable: clears all tables, reseeds identities, then inserts sample rows.
-- All users have password 123456.

-- 1. Delete all rows (child tables first)
DELETE FROM Payments;
DELETE FROM BookingSlots;
DELETE FROM Bookings;
DELETE FROM TimeSlots;
DELETE FROM FacilityPhotos;
DELETE FROM Facilities;
DELETE FROM Categories;
DELETE FROM Users;

-- 2. Reseed auto-increment tables
DBCC CHECKIDENT ('Payments', RESEED, 0);
DBCC CHECKIDENT ('BookingSlots', RESEED, 0);
DBCC CHECKIDENT ('Bookings', RESEED, 0);
DBCC CHECKIDENT ('TimeSlots', RESEED, 0);
DBCC CHECKIDENT ('FacilityPhotos', RESEED, 0);
DBCC CHECKIDENT ('Facilities', RESEED, 0);
DBCC CHECKIDENT ('Categories', RESEED, 0);

-- 3. Users (Role: 0 = student, 1 = public, 2 = admin, 3 = superAdmin)
DECLARE @hash NVARCHAR(100) = 'AQAAAAIAAYagAAAAEGyBGBzs6LQiyNF3QVuXc6Cz0yVIGikGDI6GdsXMFG6eDzkN0617JG54Tz/Zp/V35g==';

INSERT INTO Users (Email, Password, Name, Role, FailedAttempts, IsBlocked, EmailVerified, PhotoURL)
VALUES
('sa@gmail.com', @hash, 'Super Admin',    3, 0, 0, 1, 'admin.jpg'),
('a1@gmail.com', @hash, 'Jennie Kim',     2, 0, 0, 1, 'admin.jpg'),
('a2@gmail.com', @hash, 'Kim Ji-Soo',     2, 0, 0, 1, 'admin.jpg'),
('m1@gmail.com', @hash, 'Lalisa Manoban', 1, 0, 0, 1, 'm1.jpg'),
('student@student.tarc.edu.my', @hash, 'Roseanne Park',  0, 0, 0, 1, 'm2.jpg'),
('m3@gmail.com', @hash, 'Tan Wei Ming',   1, 0, 0, 1, 'photo.jpg'),
('s2@student.tarc.edu.my', @hash, 'Lee Jia Hui',    0, 0, 0, 1, 'photo.jpg'),
('s3@student.tarc.edu.my', @hash, 'Muhammad Amir',  0, 0, 0, 1, 'photo.jpg'),
('m4@gmail.com', @hash, 'Nur Aisyah Rahman', 1, 0, 0, 1, 'photo.jpg'),
('m5@gmail.com', @hash, 'Rajesh Kumar',      1, 0, 0, 1, 'photo.jpg');

-- 4. Categories
INSERT INTO Categories (Name)
VALUES
('Badminton'), ('Squash'), ('Tennis'), ('Pickleball'), ('Futsal'),
('Football'), ('Table Tennis'), ('Gym'), ('Swimming'), ('Snooker'),
('Basketball'), ('Volleyball');

-- 5. Facilities (TAR UMT Main Branch). Courts and tables hold 1, gyms and the pool more.
--    Peak surcharge is about half the hourly rate.
INSERT INTO Facilities (Name, Location, Capacity, HourlyRate, PeakSurcharge, CategoryId)
VALUES
('Badminton Court 1',      'Sports Complex',          1,   10.00,  5.00, (SELECT Id FROM Categories WHERE Name = 'Badminton')),
('Badminton Court 2',      'Sports Complex',          1,   10.00,  5.00, (SELECT Id FROM Categories WHERE Name = 'Badminton')),
('Badminton Court 3',      'Sports Complex',          1,   10.00,  5.00, (SELECT Id FROM Categories WHERE Name = 'Badminton')),
('Squash Glass Court 1',   'Sports Complex',          1,   12.00,  6.00, (SELECT Id FROM Categories WHERE Name = 'Squash')),
('Squash Glass Court 2',   'Sports Complex',          1,   12.00,  6.00, (SELECT Id FROM Categories WHERE Name = 'Squash')),
('Tennis Court 1',         'Sports Complex, Rooftop', 1,   15.00,  8.00, (SELECT Id FROM Categories WHERE Name = 'Tennis')),
('Tennis Court 2',         'Sports Complex, Rooftop', 1,   15.00,  8.00, (SELECT Id FROM Categories WHERE Name = 'Tennis')),
('Pickleball Court 1',     'Sports Complex, Rooftop', 1,   10.00,  5.00, (SELECT Id FROM Categories WHERE Name = 'Pickleball')),
('Pickleball Court 2',     'Sports Complex, Rooftop', 1,   10.00,  5.00, (SELECT Id FROM Categories WHERE Name = 'Pickleball')),
('Gymnasium',              'Sports Complex',          30,   5.00,  2.00, (SELECT Id FROM Categories WHERE Name = 'Gym')),
('Football Field',         'Arena Sky Field',         1,  120.00, 40.00, (SELECT Id FROM Categories WHERE Name = 'Football')),
('Futsal Court',           'Arena Sky Field',         1,   60.00, 20.00, (SELECT Id FROM Categories WHERE Name = 'Futsal')),
('Table Tennis Table 1',   'Arena Sky Field',         1,    5.00,  2.00, (SELECT Id FROM Categories WHERE Name = 'Table Tennis')),
('Table Tennis Table 2',   'Arena Sky Field',         1,    5.00,  2.00, (SELECT Id FROM Categories WHERE Name = 'Table Tennis')),
('Arena Gymnasium',        'Arena Sky Field',         30,   5.00,  2.00, (SELECT Id FROM Categories WHERE Name = 'Gym')),
('Swimming Pool',          'Aquatic Centre',          40,   6.00,  3.00, (SELECT Id FROM Categories WHERE Name = 'Swimming')),
('Squash Court',           'Aquatic Centre',          1,   12.00,  6.00, (SELECT Id FROM Categories WHERE Name = 'Squash')),
('Snooker Table',          'Aquatic Centre',          1,    8.00,  4.00, (SELECT Id FROM Categories WHERE Name = 'Snooker')),
('Aquatic Gymnasium',      'Aquatic Centre',          20,   5.00,  2.00, (SELECT Id FROM Categories WHERE Name = 'Gym')),
('Basketball Court 1',     'Outdoor Courts',          1,   20.00, 10.00, (SELECT Id FROM Categories WHERE Name = 'Basketball')),
('Basketball Court 2',     'Outdoor Courts',          1,   20.00, 10.00, (SELECT Id FROM Categories WHERE Name = 'Basketball')),
('3x3 Basketball Court',   'Outdoor Courts',          1,   15.00,  8.00, (SELECT Id FROM Categories WHERE Name = 'Basketball')),
('Volleyball Court 1',     'Outdoor Courts',          1,   15.00,  8.00, (SELECT Id FROM Categories WHERE Name = 'Volleyball')),
('Volleyball Court 2',     'Outdoor Courts',          1,   15.00,  8.00, (SELECT Id FROM Categories WHERE Name = 'Volleyball')),
('Outdoor Gymnasium',      'Outdoor Courts',          20,   3.00,  2.00, (SELECT Id FROM Categories WHERE Name = 'Gym'));

-- 5a. Facility photos (files in wwwroot/photos), numbered per facility
INSERT INTO FacilityPhotos (FileName, FacilityId)
VALUES
('fac-3x3-basketball-court-1.jpg',  (SELECT Id FROM Facilities WHERE Name = '3x3 Basketball Court')),
('fac-3x3-basketball-court-2.jpg',  (SELECT Id FROM Facilities WHERE Name = '3x3 Basketball Court')),
('fac-3x3-basketball-court-3.jpg',  (SELECT Id FROM Facilities WHERE Name = '3x3 Basketball Court')),
('fac-3x3-basketball-court-4.jpg',  (SELECT Id FROM Facilities WHERE Name = '3x3 Basketball Court')),
('fac-3x3-basketball-court-5.jpg',  (SELECT Id FROM Facilities WHERE Name = '3x3 Basketball Court')),
('fac-aquatic-gymnasium-1.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Aquatic Gymnasium')),
('fac-aquatic-gymnasium-2.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Aquatic Gymnasium')),
('fac-aquatic-gymnasium-3.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Aquatic Gymnasium')),
('fac-aquatic-gymnasium-4.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Aquatic Gymnasium')),
('fac-arena-gymnasium-1.jpg',     (SELECT Id FROM Facilities WHERE Name = 'Arena Gymnasium')),
('fac-arena-gymnasium-2.jpg',     (SELECT Id FROM Facilities WHERE Name = 'Arena Gymnasium')),
('fac-arena-gymnasium-3.jpg',     (SELECT Id FROM Facilities WHERE Name = 'Arena Gymnasium')),
('fac-arena-gymnasium-4.jpg',     (SELECT Id FROM Facilities WHERE Name = 'Arena Gymnasium')),
('fac-arena-gymnasium-5.jpg',     (SELECT Id FROM Facilities WHERE Name = 'Arena Gymnasium')),
('fac-badminton-court-1-1.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Badminton Court 1')),
('fac-badminton-court-2-1.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Badminton Court 2')),
('fac-badminton-court-2-2.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Badminton Court 2')),
('fac-badminton-court-3-1.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Badminton Court 3')),
('fac-badminton-court-3-2.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Badminton Court 3')),
('fac-basketball-court-1-1.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Basketball Court 1')),
('fac-basketball-court-1-2.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Basketball Court 1')),
('fac-basketball-court-2-1.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Basketball Court 2')),
('fac-basketball-court-2-2.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Basketball Court 2')),
('fac-basketball-court-2-3.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Basketball Court 2')),
('fac-basketball-court-2-4.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Basketball Court 2')),
('fac-football-field-1.jpg',      (SELECT Id FROM Facilities WHERE Name = 'Football Field')),
('fac-football-field-2.jpg',      (SELECT Id FROM Facilities WHERE Name = 'Football Field')),
('fac-football-field-3.jpg',      (SELECT Id FROM Facilities WHERE Name = 'Football Field')),
('fac-futsal-court-1.jpg',        (SELECT Id FROM Facilities WHERE Name = 'Futsal Court')),
('fac-futsal-court-2.jpg',        (SELECT Id FROM Facilities WHERE Name = 'Futsal Court')),
('fac-gymnasium-1.jpg',           (SELECT Id FROM Facilities WHERE Name = 'Gymnasium')),
('fac-gymnasium-2.jpg',           (SELECT Id FROM Facilities WHERE Name = 'Gymnasium')),
('fac-gymnasium-3.jpg',           (SELECT Id FROM Facilities WHERE Name = 'Gymnasium')),
('fac-outdoor-gymnasium-1.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Outdoor Gymnasium')),
('fac-outdoor-gymnasium-2.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Outdoor Gymnasium')),
('fac-outdoor-gymnasium-3.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Outdoor Gymnasium')),
('fac-outdoor-gymnasium-4.jpg',   (SELECT Id FROM Facilities WHERE Name = 'Outdoor Gymnasium')),
('fac-pickleball-court-1-1.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Pickleball Court 1')),
('fac-pickleball-court-1-2.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Pickleball Court 1')),
('fac-pickleball-court-1-3.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Pickleball Court 1')),
('fac-pickleball-court-2-1.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Pickleball Court 2')),
('fac-pickleball-court-2-2.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Pickleball Court 2')),
('fac-snooker-table-1.jpg',       (SELECT Id FROM Facilities WHERE Name = 'Snooker Table')),
('fac-snooker-table-2.jpg',       (SELECT Id FROM Facilities WHERE Name = 'Snooker Table')),
('fac-snooker-table-3.jpg',       (SELECT Id FROM Facilities WHERE Name = 'Snooker Table')),
('fac-snooker-table-4.jpg',       (SELECT Id FROM Facilities WHERE Name = 'Snooker Table')),
('fac-squash-court-1.jpg',        (SELECT Id FROM Facilities WHERE Name = 'Squash Court')),
('fac-squash-glass-court-1-1.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Squash Glass Court 1')),
('fac-squash-glass-court-2-1.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Squash Glass Court 2')),
('fac-squash-glass-court-2-2.jpg',  (SELECT Id FROM Facilities WHERE Name = 'Squash Glass Court 2')),
('fac-swimming-pool-1.jpg',       (SELECT Id FROM Facilities WHERE Name = 'Swimming Pool')),
('fac-swimming-pool-2.jpg',       (SELECT Id FROM Facilities WHERE Name = 'Swimming Pool')),
('fac-tennis-court-1-1.jpg',      (SELECT Id FROM Facilities WHERE Name = 'Tennis Court 1')),
('fac-tennis-court-2-1.jpg',      (SELECT Id FROM Facilities WHERE Name = 'Tennis Court 2'));

-- 6. Time slots: one-hour slots from today-14 to today+13. Slots starting at 18:00 or later are peak.
--    Sports Complex and Aquatic Centre: Mon-Fri 09:00-20:00, Sat 09:00-12:00 and 15:00-19:00, Sun 15:00-19:00
--    Arena Sky Field: daily 09:00-20:00, except Football Field daily 08:00-19:00
--    Outdoor Courts: Mon-Fri 09:00-20:00, Sat-Sun 09:00-19:00
DECLARE @today DATE = CAST(GETDATE() AS DATE);
DECLARE @day INT = -14, @hour INT, @date DATE, @dow INT, @open BIT, @outdoorOpen BIT;

WHILE @day <= 13
BEGIN
    SET @date = DATEADD(DAY, @day, @today);
    -- Day of week that does not depend on server settings: 1900-01-01 was a Monday,
    -- so 0 = Mon, 1 = Tue, ..., 5 = Sat, 6 = Sun
    SET @dow = DATEDIFF(DAY, '19000101', @date) % 7;
    SET @hour = 8;
    WHILE @hour < 20
    BEGIN
        -- Is this hour open at the Sports Complex and Aquatic Centre?
        SET @open = CASE
            WHEN @dow <= 4 AND @hour BETWEEN 9 AND 19 THEN 1
            WHEN @dow = 5  AND (@hour BETWEEN 9 AND 11 OR @hour BETWEEN 15 AND 18) THEN 1
            WHEN @dow = 6  AND @hour BETWEEN 15 AND 18 THEN 1
            ELSE 0
        END;

        -- Is this hour open at the Outdoor Courts?
        SET @outdoorOpen = CASE
            WHEN @dow <= 4 AND @hour BETWEEN 9 AND 19 THEN 1
            WHEN @dow >= 5 AND @hour BETWEEN 9 AND 18 THEN 1
            ELSE 0
        END;

        INSERT INTO TimeSlots (Date, StartTime, EndTime, IsPeak, IsBlocked, FacilityId)
        SELECT @date,
               TIMEFROMPARTS(@hour, 0, 0, 0, 0),
               TIMEFROMPARTS(@hour + 1, 0, 0, 0, 0),
               CASE WHEN @hour >= 18 THEN 1 ELSE 0 END,
               0,
               Id
        FROM Facilities
        WHERE (Location IN ('Sports Complex', 'Sports Complex, Rooftop', 'Aquatic Centre') AND @open = 1)
           OR (Location = 'Outdoor Courts' AND @outdoorOpen = 1)
           OR (Location = 'Arena Sky Field' AND Name <> 'Football Field' AND @hour BETWEEN 9 AND 19)
           OR (Name = 'Football Field' AND @hour BETWEEN 8 AND 18)
        ORDER BY Id;

        SET @hour = @hour + 1;
    END;
    SET @day = @day + 1;
END;

-- Sample blocking event: Badminton Court 1-3 closed at today+9, 15:00-18:00
UPDATE TimeSlots
SET IsBlocked = 1
WHERE FacilityId IN (SELECT Id FROM Facilities WHERE Name LIKE 'Badminton Court %')
  AND Date = DATEADD(DAY, 9, @today)
  AND StartTime IN ('15:00', '16:00', '17:00');

-- 7. Bookings, their slots (BookingSlots) and payments
--    One row per booking: day offset from today, facility, first start hour, number of back-to-back slots,
--    member, status, refund status, and whether it was checked in (10 minutes before the start).
--    Students pay 0 and have no payment. Every other booking was paid: one 'Paid' payment,
--    PaidAt one day before the slot, but never later than one hour before this script runs.
DECLARE @plan TABLE (
    No           INT,
    DayOffset    INT,
    Facility     NVARCHAR(100),
    StartHour    INT,
    Slots        INT,
    Email        NVARCHAR(100),
    Status       NVARCHAR(10),
    RefundStatus NVARCHAR(10),
    CheckedIn    BIT
);

INSERT INTO @plan VALUES
-- Past bookings
( 1, -14, 'Badminton Court 1',    15, 1, 'm1@gmail.com',                'Confirmed', 'None',      1),
( 2, -14, 'Futsal Court',         18, 2, 'm3@gmail.com',                'Confirmed', 'None',      1),
( 3, -13, 'Arena Gymnasium',      10, 1, 'student@student.tarc.edu.my', 'Confirmed', 'None',      1),
( 4, -13, 'Squash Glass Court 1', 16, 1, 'm4@gmail.com',                'Confirmed', 'None',      0),
( 5, -12, 'Tennis Court 1',       17, 2, 'm5@gmail.com',                'Confirmed', 'None',      1),
( 6, -12, 'Table Tennis Table 1', 11, 1, 's2@student.tarc.edu.my',      'Confirmed', 'None',      1),
( 7, -11, 'Swimming Pool',        15, 1, 'm1@gmail.com',                'Cancelled', 'Refunded',  0),
( 8, -11, 'Football Field',        8, 2, 'm3@gmail.com',                'Confirmed', 'None',      1),
( 9, -10, 'Badminton Court 2',    18, 1, 's3@student.tarc.edu.my',      'Confirmed', 'None',      0),
(10, -10, 'Snooker Table',        16, 2, 'm4@gmail.com',                'Confirmed', 'None',      1),
(11,  -9, 'Pickleball Court 1',   15, 1, 'm5@gmail.com',                'Cancelled', 'RefundDue', 0),
(12,  -9, 'Gymnasium',            17, 1, 'student@student.tarc.edu.my', 'Confirmed', 'None',      1),
(13,  -8, 'Futsal Court',          9, 1, 'm1@gmail.com',                'Confirmed', 'None',      0),
(14,  -8, 'Aquatic Gymnasium',    18, 1, 'm3@gmail.com',                'Confirmed', 'None',      1),
(15,  -7, 'Squash Court',         15, 2, 's2@student.tarc.edu.my',      'Confirmed', 'None',      1),
(16,  -7, 'Badminton Court 3',    16, 1, 'm4@gmail.com',                'Cancelled', 'Refunded',  0),
(17,  -6, 'Football Field',       18, 1, 'm5@gmail.com',                'Confirmed', 'None',      1),
(18,  -5, 'Table Tennis Table 2', 19, 1, 'm1@gmail.com',                'Confirmed', 'None',      1),
(19,  -5, 'Swimming Pool',        17, 1, 's3@student.tarc.edu.my',      'Confirmed', 'None',      0),
(20,  -4, 'Tennis Court 2',       15, 3, 'm3@gmail.com',                'Confirmed', 'None',      1),
(21,  -4, 'Arena Gymnasium',      12, 1, 'm4@gmail.com',                'Cancelled', 'RefundDue', 0),
(22,  -3, 'Badminton Court 1',    18, 1, 'student@student.tarc.edu.my', 'Cancelled', 'None',      0),
(23,  -2, 'Pickleball Court 2',   16, 1, 'm5@gmail.com',                'Confirmed', 'None',      1),
(24,  -2, 'Futsal Court',         19, 1, 's2@student.tarc.edu.my',      'Confirmed', 'None',      1),
(25,  -1, 'Squash Glass Court 2', 17, 2, 'm1@gmail.com',                'Confirmed', 'None',      0),
(26,  -1, 'Snooker Table',        15, 1, 'm3@gmail.com',                'Confirmed', 'None',      1),
-- Upcoming bookings
(27,   0, 'Badminton Court 1',    18, 1, 'm1@gmail.com',                'Confirmed', 'None',      0),
(28,   0, 'Futsal Court',         19, 1, 'student@student.tarc.edu.my', 'Confirmed', 'None',      0),
(29,   1, 'Tennis Court 1',       15, 2, 'm4@gmail.com',                'Confirmed', 'None',      0),
(30,   2, 'Football Field',       16, 2, 'm5@gmail.com',                'Confirmed', 'None',      0),
(31,   3, 'Squash Glass Court 1', 16, 1, 's3@student.tarc.edu.my',      'Confirmed', 'None',      0),
(32,   5, 'Swimming Pool',        15, 1, 'm3@gmail.com',                'Confirmed', 'None',      0);

-- Slots of the booking being inserted, with each slot's price
DECLARE @bookingSlots TABLE (TimeSlotId INT, Price DECIMAL(6, 2));

DECLARE @no INT = 1, @facility NVARCHAR(100), @startHour INT, @slots INT, @email NVARCHAR(100),
        @status NVARCHAR(10), @refundStatus NVARCHAR(10), @checkedIn BIT,
        @start DATETIME2, @isStudent BIT, @i INT, @slotId INT, @slotPrice DECIMAL(6, 2),
        @price DECIMAL(6, 2), @booking INT, @paidAt DATETIME2, @msg NVARCHAR(200);

WHILE @no <= (SELECT MAX(No) FROM @plan)
BEGIN
    SELECT @facility = Facility, @startHour = StartHour, @slots = Slots, @email = Email,
           @status = Status, @refundStatus = RefundStatus, @checkedIn = CheckedIn,
           @date = DATEADD(DAY, DayOffset, @today)
    FROM @plan
    WHERE No = @no;

    SET @start = DATEADD(HOUR, @startHour, CAST(@date AS DATETIME2));
    SET @isStudent = CASE WHEN (SELECT Role FROM Users WHERE Email = @email) = 0 THEN 1 ELSE 0 END;

    -- Find each slot by facility, date and start time; stop if one is missing
    DELETE FROM @bookingSlots;
    SET @i = 0;
    WHILE @i < @slots
    BEGIN
        SET @slotId = NULL;

        SELECT @slotId = s.Id,
               @slotPrice = CASE WHEN @isStudent = 1 THEN 0
                                 ELSE f.HourlyRate + CASE WHEN s.IsPeak = 1 THEN f.PeakSurcharge ELSE 0 END
                            END
        FROM TimeSlots s
        JOIN Facilities f ON f.Id = s.FacilityId
        WHERE f.Name = @facility
          AND s.Date = @date
          AND s.StartTime = TIMEFROMPARTS(@startHour + @i, 0, 0, 0, 0);

        IF @slotId IS NULL
        BEGIN
            SET @msg = CONCAT('Booking ', @no, ': slot not found for ', @facility, ' on ',
                              CONVERT(VARCHAR(10), @date, 120), ' at ', FORMAT(@startHour + @i, '00'), ':00.');
            THROW 50000, @msg, 1;
        END;

        INSERT INTO @bookingSlots VALUES (@slotId, @slotPrice);
        SET @i = @i + 1;
    END;

    SET @price = (SELECT SUM(Price) FROM @bookingSlots);

    INSERT INTO Bookings (Price, Status, HoldExpiresAt, RefundStatus, CheckedInAt, MemberEmail)
    VALUES (@price, @status, NULL, @refundStatus,
            CASE WHEN @checkedIn = 1 THEN DATEADD(MINUTE, -10, @start) ELSE NULL END,
            @email);
    SET @booking = SCOPE_IDENTITY();

    INSERT INTO BookingSlots (BookingId, TimeSlotId, Price)
    SELECT @booking, TimeSlotId, Price FROM @bookingSlots;

    -- Paid public bookings: confirmed, or cancelled with a refund (the app stores the Stripe Checkout session id, cs_test_... in test mode)
    IF @isStudent = 0 AND (@status = 'Confirmed' OR @refundStatus IN ('RefundDue', 'Refunded'))
    BEGIN
        SET @paidAt = DATEADD(DAY, -1, @start);
        IF @paidAt > DATEADD(HOUR, -1, GETDATE())
            SET @paidAt = DATEADD(HOUR, -1, GETDATE());

        INSERT INTO Payments (Amount, StripeReference, Status, PaidAt, BookingId)
        VALUES (@price, CONCAT('cs_test_sample_', FORMAT(@no, '0000')), 'Paid', @paidAt, @booking);
    END;

    SET @no = @no + 1;
END;
