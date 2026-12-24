# Feel Good

RSII fitness and wellness application. This initial slice covers demo sign-in
and administration and browsing of workouts and nutrition plans. The remaining proposal features are
tracked below.

## Double-click on macOS

Open `Run Feel Good.command` in Finder. It creates an owner-only `.env` if
needed, starts Docker Compose, waits for the API, then launches the Flutter
desktop app. First startup can take a few minutes. If macOS cannot start
Docker Desktop, open Docker Desktop manually and retry.

| App | Demo username | Fresh setup password |
| --- | --- | --- |
| Desktop | admin | `FeelGood-Admin-210211!` |
| Desktop trainer | trainer | `FeelGood-Trainer-210211!` |
| Android | member | `FeelGood-Member-210211!` |

An existing `.env` keeps its configured passwords. These are local demo
accounts. To start only the backend, run `./"Run Feel Good.command" api`.
To launch mobile, start an Android emulator and run
`./"Run Feel Good.command" android` from the project folder. Stop the local
backend with `docker compose down` from the project folder.

## Run the first slice

Copy .env.example to .env and fill the four values with local demo secrets.
Use `openssl rand -hex 32` for JWT_KEY and a separate alphanumeric database
password for POSTGRES_PASSWORD. Start Docker, then run from this folder:

~~~sh
docker compose up --build
curl --fail http://127.0.0.1:5080/health
~~~

The API applies migrations and seeds three workouts and two nutrition plans.
Use the username `admin` with DEMO_ADMIN_PASSWORD in the desktop app, or
`member` with DEMO_MEMBER_PASSWORD on Android. The demo accounts are seeded in PostgreSQL, and their passwords are
set from the environment on the first start only; changing `.env` later does not
change an existing account. Sessions last one hour and survive an API restart.

~~~sh
cd desktop/feel_good_desktop
flutter run -d macos --dart-define=API_BASE_URL=http://127.0.0.1:5080
~~~

On Windows use `-d windows`. From the mobile app folder, target an Android
emulator and use `--dart-define=API_BASE_URL=http://10.0.2.2:5080`. HTTP is
permitted on Android debug/profile builds for local testing. Serve the
release API over HTTPS or configure a narrowly scoped evaluation policy.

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

**Kontrolna tabla** shows current numbers and monthly charts of new members,
bookings, sold memberships and revenue. **Ocjene** hides unsuitable ratings
from averages and recommendations. **Postavke** controls membership sales,
notices and recommendations.

Members choose **Započni** in the details of a workout or nutrition plan to
follow it. **Aktivnost** shows followed programs, logged workouts, monthly
totals and minutes for the current week.

Workouts and plans marked **Premium** show their details only to members with a
membership. Members buy one in **Članarina** and pay on Stripe's page in the
browser. A membership does not renew by itself; buying again adds the days.
Members can request a refund, and administrators edit prices and decide on
refunds in **Članarine**.

In **Konsultacije**, the administrator adds a slot for the seeded demo
trainer. Members can book available slots, review their own bookings and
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
sends it. A failed email is tried five times, 30 seconds apart, and then kept
for a week in the `feelgood.email.failed` queue.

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

## Remaining work

- Android and Windows release verification, repository and submission.
