using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

/// <summary>
/// Optional made-up members, content and activity, so that a new installation has something to show.
/// Payments are left out, because each one must exist in Stripe too.
/// </summary>
public static class DemoData
{
    // The ids of the entries that every new database starts with.
    private const int Strength = 1, Cardio = 2, Hiit = 3, Yoga = 5;
    private const int Balanced = 1, Vegetarian = 3, HighProtein = 6;
    private const int LoseWeight = 1, BuildMuscle = 2, KeepFit = 3, ImproveHealth = 4;
    private const int NutritionSpecialty = 2;

    private static readonly (string Name, string Last, Sex Sex, int Goal, int Height, int Weight, int MonthsAgo)[] People =
    [
        ("Amina", "Hodžić", Sex.Female, LoseWeight, 168, 74, 5),
        ("Tarik", "Begić", Sex.Male, BuildMuscle, 184, 78, 4),
        ("Lejla", "Kovač", Sex.Female, KeepFit, 172, 63, 3),
        ("Marko", "Marić", Sex.Male, ImproveHealth, 179, 91, 2),
        ("Selma", "Delić", Sex.Female, KeepFit, 165, 58, 2),
        ("Ivan", "Perić", Sex.Male, LoseWeight, 181, 97, 1)
    ];

    /// <param name="hash">Turns the demo member or trainer password into a hash.</param>
    /// <returns>False when the data is already there.</returns>
    public static async Task<bool> Seed(FeelGoodDb db, Func<Account, string> hash, CancellationToken ct = default)
    {
        const string trainerId = "Demo-Trainer";
        if (await db.Accounts.AnyAsync(x => x.Id == trainerId, ct)) return false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var monthStart = new DateTime(now.Year, now.Month, 1, 9, 0, 0, DateTimeKind.Utc);

        Account Person(string id, string first, string last, string username, string role, DateTime created) => new()
        {
            Id = id, Username = username, Email = username + "@feelgood.example", FirstName = first, LastName = last,
            Role = role, PasswordHash = "", CreatedAt = created
        };
        var nutritionist = Person(trainerId, "Emina", "Suljić", "nutricionist", AccountRoles.Trainer, monthStart.AddMonths(-5));
        nutritionist.SpecialtyId = NutritionSpecialty;
        nutritionist.PasswordHash = hash(nutritionist);
        db.Accounts.Add(nutritionist);
        var members = People.Select((p, i) =>
        {
            var account = Person($"Demo-Member-{i + 1}", p.Name, p.Last, $"clan{i + 1}", AccountRoles.Member, monthStart.AddMonths(-p.MonthsAgo));
            (account.Sex, account.GoalId, account.HeightCm, account.BirthDate) = (p.Sex, p.Goal, p.Height, new DateOnly(1990 + i, 2 + i, 11));
            account.LastActiveAt = now.AddDays(-i);
            account.PasswordHash = hash(account);
            return account;
        }).ToList();
        db.Accounts.AddRange(members);

        var member = await db.Accounts.SingleAsync(x => x.Id == "Member", ct);
        if (member.DeletedAt is null)
        {
            member.GoalId ??= LoseWeight;
            member.HeightCm ??= 176;
            member.BirthDate ??= new DateOnly(1998, 6, 15);
            if (!await db.ProgressEntries.AnyAsync(x => x.OwnerId == member.Id, ct)) members.Insert(0, member);
        }

        Workout Training(string name, string text, int minutes, int type, WorkoutDifficulty level, int goal, int calories,
            bool premium = false) => new()
        {
            Name = name, Description = text, DurationMinutes = minutes, TypeId = type, Difficulty = level, GoalId = goal,
            Calories = calories, Premium = premium, Published = true, CreatedAt = now, AnnouncedAt = now
        };
        List<Workout> workouts =
        [
            Training("Brzo hodanje i lagano trčanje", "Smjenjujte tri minute brzog hodanja i jednu minutu laganog trčanja. Na kraju pet minuta hodajte polako.",
                35, Cardio, WorkoutDifficulty.Beginner, LoseWeight, 280),
            Training("HIIT za sagorijevanje kalorija", "Osam krugova: 30 sekundi rada i 30 sekundi odmora. Čučnjevi, penjač, iskoraci i visoka koljena.",
                25, Hiit, WorkoutDifficulty.Intermediate, LoseWeight, 320),
            Training("Snaga cijelog tijela s bučicama", "Četiri serije po deset ponavljanja: čučanj, potisak iznad glave, veslanje i rumunsko mrtvo dizanje.",
                50, Strength, WorkoutDifficulty.Intermediate, BuildMuscle, 360),
            Training("Jutarnja joga", "Lagani niz položaja za leđa, kukove i ramena uz mirno disanje.",
                30, Yoga, WorkoutDifficulty.Beginner, ImproveHealth, 110),
            Training("Napredni program snage", "Pet serija po pet ponavljanja: čučanj sa šipkom, potisak s klupe i mrtvo dizanje. Odmor tri minute između serija.",
                70, Strength, WorkoutDifficulty.Advanced, BuildMuscle, 480, premium: true)
        ];
        NutritionPlan Diet(string name, string text, int days, int calories, int type, int goal, bool premium,
            params (string Name, int Kcal, int Protein, int Carbs, int Fat)[] meals)
        {
            var plan = new NutritionPlan
            {
                Name = name, Description = text, DurationDays = days, DailyCalories = calories, DietTypeId = type, GoalId = goal,
                MealSchedule = string.Join("\n", meals.Select(m => m.Name)), Premium = premium, Published = true, CreatedAt = now, AnnouncedAt = now
            };
            plan.Meals.AddRange(meals.Select((m, i) => new NutritionMeal
            {
                Position = i + 1, Name = m.Name, Calories = m.Kcal, ProteinG = m.Protein, CarbsG = m.Carbs, FatG = m.Fat
            }));
            return plan;
        }
        List<NutritionPlan> plans =
        [
            Diet("Lagani kalorijski deficit", "Uravnoteženi obroci s manje kalorija i dovoljno proteina.", 28, 1800, Balanced, LoseWeight, false,
                ("Doručak: zobene pahuljice s jogurtom i voćem", 430, 22, 62, 10), ("Ručak: piletina, riža i salata", 620, 45, 68, 17),
                ("Užina: jabuka i orasi", 230, 5, 25, 13), ("Večera: riba i povrće iz rerne", 520, 40, 38, 22)),
            Diet("Vegetarijanska sedmica", "Mahunarke, jaja, mliječni proizvodi i sezonsko povrće.", 7, 2000, Vegetarian, KeepFit, false,
                ("Doručak: omlet s povrćem", 450, 26, 28, 25), ("Ručak: čorba od leće i integralni hljeb", 680, 32, 98, 16),
                ("Užina: grčki jogurt s medom", 250, 15, 30, 7), ("Večera: tjestenina s povrćem i sirom", 620, 26, 82, 20)),
            Diet("Visokoproteinski plan za mišićnu masu", "Više proteina i ugljikohidrata raspoređenih kroz pet obroka.", 30, 2900, HighProtein, BuildMuscle, true,
                ("Doručak: jaja, zob i banana", 700, 42, 80, 24), ("Užina: svježi sir i voće", 400, 32, 45, 9),
                ("Ručak: junetina, krompir i salata", 800, 58, 80, 27), ("Užina: smuti s proteinima", 400, 35, 45, 9), ("Večera: losos i riža", 600, 42, 58, 22))
        ];
        db.Workouts.AddRange(workouts);
        db.NutritionPlans.AddRange(plans);
        await db.SaveChangesAsync(ct);
        db.ContentImages.AddRange(workouts.Zip(["running", "hiit", "dumbbells", "yoga", "barbell"], (workout, picture) => new ContentImage
        {
            WorkoutId = workout.Id, ContentType = ContentPictures.ContentType, Content = ContentPictures.Read(picture), UpdatedAt = now
        }));
        db.ContentImages.AddRange(plans.Zip(["deficit", "vegetarian", "protein"], (plan, picture) => new ContentImage
        {
            NutritionPlanId = plan.Id, ContentType = ContentPictures.ContentType, Content = ContentPictures.Read(picture), UpdatedAt = now
        }));

        for (var i = 0; i < members.Count; i++)
        {
            var owner = members[i];
            var target = People[Math.Max(0, i - 1)];
            var losing = owner.GoalId is LoseWeight or ImproveHealth;
            var weight = owner.Id == "Member" ? 84m : target.Weight;
            for (var week = 9; week >= 0; week--)
                db.ProgressEntries.Add(new ProgressEntry
                {
                    OwnerId = owner.Id, Day = today.AddDays(-7 * week), Metric = ProgressMetric.Weight, HeightCm = owner.HeightCm,
                    Value = weight + (losing ? 1 : -1) * 0.4m * week
                });
            for (var day = 6; day >= 0; day--)
            {
                db.ProgressEntries.Add(new ProgressEntry { OwnerId = owner.Id, Day = today.AddDays(-day), Metric = ProgressMetric.Water, Value = 1250 + 250 * ((day * 3 + i) % 5) });
                db.ProgressEntries.Add(new ProgressEntry { OwnerId = owner.Id, Day = today.AddDays(-day), Metric = ProgressMetric.Calories, Value = 1700 + 90 * ((day * 2 + i) % 6) });
            }
            // Only the first four are open to everybody; the others need a membership.
            var favourite = workouts[i % 4];
            for (var n = 0; n < 6; n++)
            {
                var done = workouts[(n % 3 == 2 ? i + 1 : i) % 4];
                var day = today.AddDays(-3 * n - i % 3);
                db.WorkoutLogs.Add(new WorkoutLog
                {
                    AccountId = owner.Id, WorkoutId = done.Id, Name = done.Name, TypeId = done.TypeId, Day = day,
                    DurationMinutes = done.DurationMinutes, Calories = done.Calories, CreatedAt = day.ToDateTime(new TimeOnly(0, 5), DateTimeKind.Utc)
                });
            }
            if (!await db.Enrollments.AnyAsync(x => x.AccountId == owner.Id, ct))
            {
                db.Enrollments.Add(new Enrollment { AccountId = owner.Id, WorkoutId = favourite.Id, StartedAt = now.AddDays(-20) });
                db.Enrollments.Add(new Enrollment { AccountId = owner.Id, NutritionPlanId = plans[i % 2].Id, StartedAt = now.AddDays(-15) });
            }
            for (var n = 0; n < 3; n++)
                db.ContentRatings.Add(new ContentRating { AccountId = owner.Id, WorkoutId = workouts[(i + n) % 4].Id, Score = (short)(5 - (i + n) % 3), RatedAt = now.AddDays(-i - n) });
            db.ContentRatings.Add(new ContentRating { AccountId = owner.Id, NutritionPlanId = plans[i % 2].Id, Score = (short)(4 + i % 2), RatedAt = now.AddDays(-i) });
        }

        string[] trainers = ["Trainer", trainerId];
        // Slots start at 06:15 and 16:15 UTC, two for each trainer on their days.
        DateTime At(int days, int hour) => now.Date.AddDays(days).AddHours(hour).AddMinutes(15);
        ConsultationSlot Slot(string trainer, DateTime starts) => new() { TrainerId = trainer, StartsAt = starts, EndsAt = starts.AddMinutes(45) };
        void Book(ConsultationSlot slot, Account owner, DateTime booked, params BookingStatus[] steps)
        {
            var booking = new ConsultationBooking { Slot = slot, MemberId = owner.Id, Status = steps.Length == 0 ? BookingStatus.Pending : steps[^1] };
            booking.Changes.Add(new BookingChange { ActorId = owner.Id, Status = BookingStatus.Pending, At = booked });
            foreach (var step in steps)
                booking.Changes.Add(new BookingChange
                {
                    ActorId = slot.TrainerId, Status = step, At = step == BookingStatus.Completed ? slot.EndsAt : booked.AddHours(3)
                });
            db.ConsultationBookings.Add(booking);
        }
        for (var month = 5; month >= 1; month--)
            for (var n = 0; n < 7 - month; n++)
            {
                var starts = monthStart.AddMonths(-month).AddDays(2 + 3 * n).AddHours(1);
                var candidates = members.Where(x => x.CreatedAt < starts.AddDays(-2) || x.Id == "Member").ToList();
                if (candidates.Count > 0)
                    Book(Slot(trainers[n % 2], starts), candidates[n % candidates.Count], starts.AddDays(-2), BookingStatus.Confirmed, BookingStatus.Completed);
            }
        Book(Slot(trainers[0], At(3, 16)), members[0], now, BookingStatus.Confirmed);
        Book(Slot(trainers[1], At(5, 6)), members[0], now);
        Book(Slot(trainers[1], At(4, 16)), members[1], now);
        foreach (var days in new[] { 6, 7, 8, 9 })
        {
            db.ConsultationSlots.Add(Slot(trainers[days % 2], At(days, 6)));
            db.ConsultationSlots.Add(Slot(trainers[days % 2], At(days, 16)));
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
