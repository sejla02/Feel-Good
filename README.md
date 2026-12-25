# Feel Good

Fitness and wellness platform, a seminar project for Razvoj softvera II (FIT
Mostar). Members use the mobile app; administrators and trainers use the
desktop app. How recommendations work is described in
[docs/recommender-dokumentacija.md](docs/recommender-dokumentacija.md) (Bosnian).

| Part | Technology | Folder |
| --- | --- | --- |
| API | ASP.NET Core, EF Core, PostgreSQL | `backend/src/FeelGood.API` and its layers |
| Email worker | .NET worker, RabbitMQ | `backend/src/FeelGood.Worker` |
| Mobile app | Flutter | `mobile/feel_good_mobile` |
| Desktop app | Flutter | `desktop/feel_good_desktop` |
| Shared screens | Flutter package | `clients/feel_good_client` |

## Sign in

| App | Username | Password in a fresh setup |
| --- | --- | --- |
| Desktop, administrator | `admin` | `FeelGood-Admin-210211!` |
| Desktop, trainer | `trainer` | `FeelGood-Trainer-210211!` |
| Mobile, member | `member` | `FeelGood-Member-210211!` |

These are local demo accounts. Their passwords come from `.env` on the first
start only; changing `.env` later does not change an existing account.

With `DEMO_DATA=true` the first start also adds made-up members `clan1` to
`clan6` (member password), a second trainer `nutricionist` (trainer password),
workouts, plans, consultations and progress records. There are no made-up
payments, because every payment must exist in Stripe too.

## Start on macOS

Open `Run Feel Good.command` in Finder. It creates `.env` if needed, starts
Docker Compose, waits for the API and opens the desktop app. The first start
can take a few minutes. For the mobile app, start an Android emulator and run
`./"Run Feel Good.command" android`; `./"Run Feel Good.command" api` starts
only the backend.

## Start on any system

1. For evaluation, extract `.env-tajne.zip` in this folder with the password sent
   on DLWMS (use 7-Zip or WinRAR; the built-in Windows extractor cannot open it)
   and check that the file is named `.env`. Otherwise copy `.env.example` to `.env` and fill `POSTGRES_PASSWORD` (letters and digits),
   `JWT_KEY` (at least 32 characters) and the three `DEMO_..._PASSWORD` values.
   The rest can stay as it is. When you change `API_PORT`, use the same port in
   `API_BASE_URL` below.
2. Run `docker compose up -d --build` in this folder.
3. Check that `http://localhost:5080/health` answers.
4. Start the apps:

~~~sh
cd desktop/feel_good_desktop
flutter run -d windows --dart-define=API_BASE_URL=http://localhost:5080

cd mobile/feel_good_mobile
flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5080
~~~

`10.0.2.2` is how an Android emulator reaches the computer it runs on. Stop the
backend with `docker compose down`; the data stays in a Docker volume.

## Release builds

~~~sh
cd mobile/feel_good_mobile
flutter build apk --release --dart-define=API_BASE_URL=http://10.0.2.2:5080

cd desktop/feel_good_desktop
flutter build windows --release --dart-define=API_BASE_URL=http://localhost:5080
~~~

The APK is in `build/app/outputs/flutter-apk`, the Windows app in
`build/windows/x64/runner/Release`. A Windows build needs a Windows computer; without
one, run the **Windows app** workflow under Actions on GitHub and download its
`windows-release` result. On macOS use `flutter build macos`. The release APK allows plain HTTP only to
the emulator's own computer, so any other server needs HTTPS. It is signed with
the debug key, which is enough for evaluation but not for Google Play.

## What the apps do

After signing in, a member sees **Početna**: today's calories and water, weight
with this month's change, a week of water, the next consultations and
recommendations.

On desktop, create and publish a workout. Search for it and open its details
on mobile. Unpublish it on desktop and reload the mobile catalog. The
workout should disappear for members and remain visible to admins.

On desktop, open **Planovi ishrane** to create, edit and publish a plan
with its duration, daily calories and meal schedule. On mobile, select
**Ishrana** to search public plans and view their details. Drafts are
visible to administrators.

On mobile, open **Napredak** to record calories, water, weight with height,
or body measurements. The page shows today's totals, the latest weight and
BMI, and paginated history. Register an account on mobile for separate progress records. The shared
member demo login always opens the same account. The desktop **Korisnici**
page supports search by name, username and email. Administrators add members
and trainers there, edit, activate or deactivate them and see their history.
Deleting an account removes personal data for good; payments, bookings,
messages and ratings stay without the person's name.

**Šifarnici** holds the lists used in forms and filters: workout types, diet
types, goals and trainer specialties. Entries that are in use can be renamed
but not deleted. Workouts and plans can have a picture, which members see in
the catalog, recommendations and notices; it is chosen while editing them.

**Kontrolna tabla** shows current numbers and monthly charts of new members,
bookings, sold memberships and revenue. **Ocjene** hides unsuitable ratings
from averages and recommendations. **Postavke** controls membership sales,
notices and recommendations.

Members choose **Započni** in the details of a workout or nutrition plan to
follow it. **Aktivnost** shows followed programs, logged workouts, monthly
totals and minutes for the current week.

Workouts and plans marked **Premium** show their details only to members with a
membership. Members buy one in **Članarina** and pay on Stripe's page in the
browser, which then returns them to the Android app. A membership does not renew by itself; buying again adds the days.
Members can request a refund, and administrators edit prices and decide on
refunds in **Članarine**.

In **Konsultacije**, the administrator adds slots for trainers. Members can book available slots, review their own bookings and
cancel before the slot starts. Slots without bookings can be moved, and
slots without an active booking can be deleted. Administrators can confirm, reject with a
reason, cancel or mark completed after the slot ends. Each status change is
recorded. **Obavijesti** holds notices about consultations, payments and newly
published workouts and plans; trainers hear about booking requests. The button
shows how many are unread. Notices appear while the app is open; they are not
sent as push notifications to a closed app.

A trainer can sign in through the desktop app to add their own slots,
manage bookings and message their assigned members. Members open **Poruke**
in **Moje rezervacije**. Only the participants can read or send messages.
**Izvještaji** exports printable reports for accounts, both catalogs and
consultations, and for transactions in a chosen period. **Napredak** charts up to 14 recorded weights.

Members can save interests under **Preporuke** and rate published content
in its details. Recommendations use content-based filtering: each item gets
points for matching the member's interests, goal, BMI of the last recorded
weight (adults only), recently logged or followed types, own ratings and
experience. The two strongest signals are shown as the explanation. Members
without any signals see the best rated and most followed content. The weights
can be changed in **Postavke** on desktop.

## Turn on Stripe test payments

Payments stay switched off until `.env` contains a Stripe **test** secret key
(`sk_test_...`); live keys are refused. Never commit `.env`.

1. Copy the test secret key from the Stripe dashboard to `STRIPE_SECRET_KEY`.
2. Restart with `docker compose up -d --build`.
3. Pay with Stripe's test card `4242 4242 4242 4242`, any future date and any CVC.

The app asks Stripe for the result when the member returns to it, so a webhook
is optional locally. To receive webhooks as well, run
`stripe listen --forward-to localhost:5080/api/stripe/webhook` and copy the
printed `whsec_...` value to `STRIPE_WEBHOOK_SECRET`.

## Email and RabbitMQ

**Zaboravljena lozinka?** on the sign-in page emails a code that is valid for
30 minutes and works once. A changed password is confirmed by email too.

The API saves each email request in the database and hands it over to
RabbitMQ. The separate worker (`FeelGood.Worker`) takes it from there and
sends it. A failed email is tried five times, waiting 10, 20, 40 and 80 seconds
in between, and then kept for a week in the `feelgood.emails.failed` queue.

Without further settings, all emails arrive in a local test mailbox at
`http://localhost:8025` and nothing leaves the computer. For real delivery,
set `SMTP_HOST`, `SMTP_PORT`, `SMTP_USERNAME`, `SMTP_PASSWORD` and `SMTP_FROM`
in `.env` and restart. The connection is always encrypted when a username is
set.

## Run the tests

The tests run the real API against a temporary PostgreSQL database and RabbitMQ in Docker
and never touch your own data:

    docker compose --profile test run --rm --build tests
    docker compose --profile test rm -sf test-database test-rabbitmq

## Submission

1. Pack `.env` into a password-protected ZIP (AES-256) and commit only the ZIP.
   The command asks for the password:

   ~~~sh
   bsdtar -a -cf .env-tajne.zip --options zip:encryption=aes256 .env
   ~~~

2. Build the release APK and the Windows app as described above. Put the APK and
   the whole Windows `Release` folder into `fit-build-YYYY-MM-DD.zip`.
3. On GitHub, create a draft release with a tag like `predaja-YYYY-MM-DD`, add
   the ZIP and publish it.
4. Submit the link to that release and the password on DLWMS.

## Known limits

- Notices appear only while the app is open; there are no push notifications.
- The Windows build is only checked to start; it was not tested further on Windows.
