part of 'feel_good_client.dart';

const _months = [
  'jan',
  'feb',
  'mar',
  'apr',
  'maj',
  'jun',
  'jul',
  'aug',
  'sep',
  'okt',
  'nov',
  'dec',
];

/// Asks for confirmation of an action.
Future<bool> _confirm(
  BuildContext context,
  String title,
  String text,
  String action,
) async =>
    await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(title),
        content: Text(text),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Odustani'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: Text(action),
          ),
        ],
      ),
    ) ??
    false;

/// Loading and error state shared by the administration screens.
mixin _Running<T extends StatefulWidget> on State<T> {
  bool busy = false;
  String? error;

  Future<void> run(Future<void> Function() action) async {
    if (busy) return;
    setState(() {
      busy = true;
      error = null;
    });
    try {
      await action();
    } catch (failure) {
      if (mounted) error = failure.toString();
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  List<Widget> get progress => [
    if (busy) const LinearProgressIndicator(),
    if (error case final message?)
      Text(
        message,
        style: TextStyle(color: Theme.of(context).colorScheme.error),
      ),
  ];
}

/// Numbers and monthly charts on the dashboard.
class _PlatformStats extends StatefulWidget {
  const _PlatformStats({
    required this.api,
    required this.version,
    required this.onSessionEnded,
  });

  final Api api;
  final int version;
  final VoidCallback onSessionEnded;

  @override
  State<_PlatformStats> createState() => _PlatformStatsState();
}

class _PlatformStatsState extends State<_PlatformStats> with _Running {
  Json? data;
  int months = 6;
  bool table = false;

  @override
  void initState() {
    super.initState();
    run(load);
  }

  @override
  void didUpdateWidget(_PlatformStats old) {
    super.didUpdateWidget(old);
    if (old.version != widget.version && widget.api.token != null) run(load);
  }

  Future<void> load() async {
    try {
      final result = await widget.api.send(
        'GET',
        '/api/admin/dashboard?months=$months',
      );
      if (mounted) data = result;
    } finally {
      if (mounted && widget.api.token == null) widget.onSessionEnded();
    }
  }

  @override
  Widget build(BuildContext context) {
    final stats = data;
    if (stats == null)
      return Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: progress,
      );
    final series = (stats['months'] as List).cast<Json>();
    final members = stats['members'] as int;
    final revenue = stats['revenue'] as num;
    final current = series.last['revenue'] as num;
    final charts = [
      ('Novi članovi', 'newMembers', false),
      ('Rezervacije konsultacija', 'bookings', false),
      ('Prodane Premium članarine', 'memberships', false),
      ('Prihod (KM)', 'revenue', true),
    ];
    String show(Json month, String key, bool money) =>
        money ? _price(month[key]) : '${month[key]}';
    const blue = Color(0xff3277d9);
    const orange = Color(0xffd87426);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        ...progress,
        Wrap(
          spacing: 14,
          runSpacing: 14,
          children: [
            _metric('Članovi', members, Icons.people_outline, _violet),
            _metric(
              'Aktivni (30 dana)',
              stats['activeMembers'],
              Icons.bolt,
              _green,
            ),
            _metric(
              'Aktivne članarine',
              stats['activeMemberships'],
              Icons.workspace_premium,
              orange,
            ),
            _metric(
              'Konsultacije na čekanju',
              stats['pendingBookings'],
              Icons.hourglass_empty,
              blue,
            ),
            _metric(
              'Zakazane konsultacije',
              stats['upcomingBookings'],
              Icons.event_available,
              _violet,
            ),
            _metric(
              'Završene konsultacije',
              stats['completedBookings'],
              Icons.task_alt,
              _green,
            ),
            _metric('Ukupan prihod', _price(revenue), Icons.payments, _green),
            _metric('Prihod ovog mjeseca', _price(current), Icons.today, blue),
            _metric(
              'Prosjek po članu',
              _price(members == 0 ? 0 : revenue / members),
              Icons.person_outline,
              _violet,
            ),
            _metric(
              'Vraćen novac',
              _price(stats['refunded']),
              Icons.undo,
              orange,
            ),
            _metric(
              'Otvoreni povrati',
              stats['openRefunds'],
              Icons.pending_actions,
              orange,
            ),
          ],
        ),
        const SizedBox(height: 20),
        Row(
          children: [
            const Expanded(
              child: Text(
                'Kretanje po mjesecima',
                style: TextStyle(
                  color: _ink,
                  fontSize: 18,
                  fontWeight: FontWeight.bold,
                ),
              ),
            ),
            TextButton.icon(
              onPressed: () => setState(() => table = !table),
              icon: Icon(table ? Icons.bar_chart : Icons.table_rows_outlined),
              label: Text(table ? 'Grafikoni' : 'Tabela'),
            ),
            const SizedBox(width: 12),
            DropdownButton<int>(
              value: months,
              items: [
                for (final count in [3, 6, 12])
                  DropdownMenuItem(
                    value: count,
                    child: Text('$count mjesec${count == 3 ? 'a' : 'i'}'),
                  ),
              ],
              onChanged: busy
                  ? null
                  : (value) => run(() async {
                      months = value!;
                      await load();
                    }),
            ),
          ],
        ),
        const SizedBox(height: 10),
        if (table)
          _surface(
            SingleChildScrollView(
              scrollDirection: Axis.horizontal,
              child: DataTable(
                columns: [
                  const DataColumn(label: Text('Mjesec')),
                  for (final (title, _, _) in charts)
                    DataColumn(label: Text(title), numeric: true),
                ],
                rows: [
                  for (final month in series)
                    DataRow(
                      cells: [
                        DataCell(
                          Text(
                            '${_months[(month['month'] as int) - 1]} ${month['year']}',
                          ),
                        ),
                        for (final (_, key, money) in charts)
                          DataCell(Text(show(month, key, money))),
                      ],
                    ),
                ],
              ),
            ),
          )
        else
          LayoutBuilder(
            builder: (context, box) {
              final width = box.maxWidth >= 640
                  ? (box.maxWidth - 14) / 2
                  : box.maxWidth;
              return Wrap(
                spacing: 14,
                runSpacing: 14,
                children: [
                  for (final (title, key, money) in charts)
                    SizedBox(
                      width: width,
                      child: _MonthChart(
                        title: title,
                        months: series,
                        values: [for (final month in series) month[key] as num],
                        show: (month) => show(month, key, money),
                      ),
                    ),
                ],
              );
            },
          ),
        const SizedBox(height: 8),
        const Text(
          'Prihod ne uključuje vraćene uplate. Mjeseci se računaju po UTC vremenu.',
          style: TextStyle(color: _muted, fontSize: 12),
        ),
      ],
    );
  }
}

class _MonthChart extends StatelessWidget {
  const _MonthChart({
    required this.title,
    required this.months,
    required this.values,
    required this.show,
  });

  final String title;
  final List<Json> months;
  final List<num> values;
  final String Function(Json month) show;

  @override
  Widget build(BuildContext context) {
    const plot = 96.0;
    final high = values.reduce((a, b) => a > b ? a : b);
    final highest = values.lastIndexOf(high);
    return _surface(
      Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              title,
              style: const TextStyle(color: _ink, fontWeight: FontWeight.bold),
            ),
            const SizedBox(height: 12),
            if (high == 0)
              const SizedBox(
                height: plot + 42,
                child: Center(
                  child: Text(
                    'Nema podataka za odabrani period.',
                    style: TextStyle(color: _muted),
                  ),
                ),
              )
            else
              Row(
                children: [
                  for (var index = 0; index < months.length; index++)
                    Expanded(
                      child: Tooltip(
                        message:
                            '${_months[(months[index]['month'] as int) - 1]} ${months[index]['year']}: ${show(months[index])}',
                        child: SizedBox(
                          height: plot + 42,
                          child: Column(
                            mainAxisAlignment: MainAxisAlignment.end,
                            children: [
                              // Only the highest value is written; others are in the tooltip and the table.
                              if (index == highest)
                                SizedBox(
                                  height: 18,
                                  child: OverflowBox(
                                    maxWidth: 120,
                                    child: Text(
                                      show(months[index]),
                                      style: const TextStyle(
                                        color: _ink,
                                        fontSize: 12,
                                      ),
                                    ),
                                  ),
                                ),
                              Container(
                                width: 18,
                                height: values[index] == 0
                                    ? 0
                                    : 4 + (plot - 4) * values[index] / high,
                                decoration: const BoxDecoration(
                                  color: _violet,
                                  borderRadius: BorderRadius.vertical(
                                    top: Radius.circular(4),
                                  ),
                                ),
                              ),
                              const Divider(height: 1),
                              const SizedBox(height: 4),
                              Text(
                                _months[(months[index]['month'] as int) - 1],
                                style: const TextStyle(
                                  color: _muted,
                                  fontSize: 12,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                    ),
                ],
              ),
          ],
        ),
      ),
    );
  }
}

class _AdminRatings extends StatefulWidget {
  const _AdminRatings({required this.api});

  final Api api;

  @override
  State<_AdminRatings> createState() => _AdminRatingsState();
}

class _AdminRatingsState extends State<_AdminRatings> with _Running {
  final search = TextEditingController();
  List<Json> items = [];
  int page = 1;
  int total = 0;
  int kind = 0;
  int score = 0;
  bool? hidden;

  @override
  void initState() {
    super.initState();
    run(() => load(1));
  }

  @override
  void dispose() {
    search.dispose();
    super.dispose();
  }

  Future<void> load(int number) async {
    final query = Uri(
      queryParameters: {
        'page': '$number',
        'search': search.text.trim(),
        if (kind > 0) 'kind': '$kind',
        if (score > 0) 'score': '$score',
        if (hidden != null) 'hidden': '$hidden',
      },
    ).query;
    final data = await widget.api.send('GET', '/api/admin/ratings?$query');
    if (!mounted) return;
    items = (data['items'] as List).cast<Json>();
    total = data['total'] as int;
    page = number;
  }

  Future<void> toggle(Json rating) => run(() async {
    await widget.api.send('PUT', '/api/admin/ratings/${rating['id']}/hidden', {
      'hidden': rating['hidden'] != true,
    });
    await load(page);
  });

  Widget filter<V>(V value, Map<V, String> options, void Function(V) apply) =>
      DropdownButton<V>(
        value: value,
        items: [
          for (final MapEntry(:key, :value) in options.entries)
            DropdownMenuItem(value: key, child: Text(value)),
        ],
        onChanged: busy
            ? null
            : (choice) => run(() async {
                apply(choice as V);
                await load(1);
              }),
      );

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Moderacija ocjena')),
    backgroundColor: const Color(0xfff5f6f8),
    body: Padding(
      padding: const EdgeInsets.all(24),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          TextField(
            controller: search,
            maxLength: 120,
            decoration: InputDecoration(
              labelText: 'Sadržaj ili član',
              suffixIcon: IconButton(
                tooltip: 'Pretraži',
                icon: const Icon(Icons.search),
                onPressed: busy ? null : () => run(() => load(1)),
              ),
            ),
            onSubmitted: (_) => run(() => load(1)),
          ),
          Wrap(
            spacing: 16,
            children: [
              filter(kind, const {
                0: 'Sav sadržaj',
                1: 'Treninzi',
                2: 'Planovi ishrane',
              }, (value) => kind = value),
              filter(score, {
                0: 'Sve ocjene',
                for (var value = 1; value <= 5; value++) value: 'Ocjena $value',
              }, (value) => score = value),
              filter<bool?>(hidden, const {
                null: 'Vidljive i skrivene',
                false: 'Samo vidljive',
                true: 'Samo skrivene',
              }, (value) => hidden = value),
            ],
          ),
          const Text(
            'Skrivena ocjena ne utiče na prosjek ni na popularnost sadržaja.',
            style: TextStyle(color: _muted),
          ),
          ...progress,
          Expanded(
            child: ListView(
              children: [
                if (items.isEmpty && !busy)
                  const ListTile(title: Text('Nema ocjena za prikaz.')),
                for (final item in items)
                  Card(
                    child: ListTile(
                      leading: Icon(
                        item['kind'] == 2
                            ? Icons.restaurant_menu
                            : Icons.fitness_center,
                      ),
                      title: Text('${item['content']} · ${item['score']} / 5'),
                      subtitle: Text(
                        [
                          '${item['memberName']} (${item['username']})',
                          if (item['ratedAt'] != null)
                            _localDay(item['ratedAt']),
                          if (item['hidden'] == true) 'Skrivena',
                        ].join(' · '),
                      ),
                      trailing: TextButton(
                        onPressed: busy ? null : () => toggle(item),
                        child: Text(
                          item['hidden'] == true ? 'Prikaži' : 'Sakrij',
                        ),
                      ),
                    ),
                  ),
              ],
            ),
          ),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              TextButton(
                onPressed: busy || page == 1
                    ? null
                    : () => run(() => load(page - 1)),
                child: const Text('Prethodna'),
              ),
              Text('Stranica $page · ukupno $total'),
              TextButton(
                onPressed: busy || page * 20 >= total
                    ? null
                    : () => run(() => load(page + 1)),
                child: const Text('Sljedeća'),
              ),
            ],
          ),
        ],
      ),
    ),
  );
}

class _AdminSettings extends StatefulWidget {
  const _AdminSettings({required this.api});

  final Api api;

  @override
  State<_AdminSettings> createState() => _AdminSettingsState();
}

class _AdminSettingsState extends State<_AdminSettings> with _Running {
  static const route = '/api/admin/settings';
  static const weights = {
    'interestWeight': 'Upisani interesi',
    'goalWeight': 'Cilj iz profila',
    'activityWeight': 'Aktivnosti člana',
    'ratingWeight': 'Ocjene člana',
    'bmiWeight': 'BMI',
    'levelWeight': 'Nivo iskustva',
    'popularityWeight': 'Popularnost',
  };
  Json? settings;

  @override
  void initState() {
    super.initState();
    run(() async {
      final data = await widget.api.send('GET', route);
      if (mounted) settings = data;
    });
  }

  Future<void> save() => run(() async {
    await widget.api.send('PUT', route, settings);
    if (mounted)
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(const SnackBar(content: Text('Postavke su sačuvane.')));
  });

  Widget toggle(String key, String title, String text) => SwitchListTile(
    title: Text(title),
    subtitle: Text(text),
    value: settings![key] as bool,
    onChanged: busy ? null : (value) => setState(() => settings![key] = value),
  );

  Widget slider(
    String key,
    String title,
    double min,
    double max,
    int divisions, {
    bool whole = false,
  }) {
    final value = (settings![key] as num).toDouble();
    final text = whole
        ? '${value.round()}'
        : value.toStringAsFixed(1).replaceFirst('.', ',');
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 16),
      child: Row(
        children: [
          SizedBox(width: 170, child: Text(title)),
          Expanded(
            child: Slider(
              value: value,
              min: min,
              max: max,
              divisions: divisions,
              label: text,
              onChanged: busy
                  ? null
                  : (next) => setState(
                      () => settings![key] = whole
                          ? next.round()
                          : (next * 10).round() / 10,
                    ),
            ),
          ),
          SizedBox(width: 32, child: Text(text, textAlign: TextAlign.end)),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final titles = Theme.of(context).textTheme;
    return Scaffold(
      appBar: AppBar(title: const Text('Postavke platforme')),
      backgroundColor: const Color(0xfff5f6f8),
      body: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 720),
          child: ListView(
            padding: const EdgeInsets.all(24),
            children: [
              ...progress,
              if (settings != null) ...[
                Text('Prodaja i obavijesti', style: titles.titleLarge),
                const SizedBox(height: 8),
                _surface(
                  Column(
                    children: [
                      toggle(
                        'premiumSales',
                        'Prodaja Premium članarina',
                        'Kada je isključena, nove kupovine nisu moguće. Postojeće članarine i dalje vrijede.',
                      ),
                      toggle(
                        'consultationNotices',
                        'Obavijesti o konsultacijama',
                        'Član i trener dobijaju obavijest o promjenama rezervacije.',
                      ),
                      toggle(
                        'contentNotices',
                        'Obavijesti o novom sadržaju',
                        'Članovi dobijaju obavijest kada se trening ili plan ishrane prvi put objavi.',
                      ),
                      toggle(
                        'paymentNotices',
                        'Obavijesti o uplatama',
                        'Članovi dobijaju obavijest o uplati i povratu novca.',
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 20),
                Text('Sistem preporuke', style: titles.titleLarge),
                const SizedBox(height: 8),
                _surface(
                  Column(
                    children: [
                      toggle(
                        'recommendationsEnabled',
                        'Preporuke',
                        'Kada su isključene, članovi ne vide preporučeni sadržaj.',
                      ),
                      slider(
                        'recommendationsPerKind',
                        'Broj po vrsti sadržaja',
                        1,
                        10,
                        9,
                        whole: true,
                      ),
                      const Divider(),
                      const ListTile(
                        title: Text('Koliko utiče koji podatak'),
                        subtitle: Text(
                          'Veći broj znači veći uticaj. Podatak s vrijednošću 0 se ne koristi.',
                        ),
                      ),
                      for (final MapEntry(:key, :value) in weights.entries)
                        slider(key, value, 0, 5, 50),
                      const SizedBox(height: 8),
                    ],
                  ),
                ),
                const SizedBox(height: 16),
                const Text(
                  'Cijene članarina se uređuju u meniju Članarine, a dostupnost sadržaja na karticama treninga i planova.',
                  style: TextStyle(color: _muted),
                ),
                const SizedBox(height: 16),
                FilledButton(
                  onPressed: busy ? null : save,
                  child: const Text('Sačuvaj postavke'),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

class _AccountHistoryPage extends StatefulWidget {
  const _AccountHistoryPage({required this.api, required this.account});

  final Api api;
  final Json account;

  @override
  State<_AccountHistoryPage> createState() => _AccountHistoryPageState();
}

class _AccountHistoryPageState extends State<_AccountHistoryPage>
    with _Running {
  static const kinds = [
    ('Trening', Icons.fitness_center),
    ('Program', Icons.playlist_add_check),
    ('Konsultacija', Icons.event_available),
    ('Uplata', Icons.payments),
    ('Ocjena', Icons.star_outline),
  ];
  Json? data;

  @override
  void initState() {
    super.initState();
    run(() async {
      final result = await widget.api.send(
        'GET',
        '/api/admin/accounts/${widget.account['id']}/history',
      );
      if (mounted) data = result;
    });
  }

  @override
  Widget build(BuildContext context) {
    final history = data;
    return Scaffold(
      appBar: AppBar(
        title: Text(
          '${widget.account['firstName']} ${widget.account['lastName']}',
        ),
      ),
      backgroundColor: const Color(0xfff5f6f8),
      body: ListView(
        padding: const EdgeInsets.all(24),
        children: [
          ...progress,
          if (history != null) ...[
            Text(
              [
                '${widget.account['email']} · ${_roles[widget.account['role']]}',
                'Račun otvoren: ${_localDay(history['createdAt'])}',
                'Posljednja aktivnost: ${history['lastActiveAt'] == null ? 'nije zabilježena' : _slotTime(history['lastActiveAt'] as String)}',
                if (history['premiumUntil'] != null)
                  'Premium do: ${_localDay(history['premiumUntil'])}',
              ].join('\n'),
            ),
            const SizedBox(height: 16),
            Wrap(
              spacing: 14,
              runSpacing: 14,
              children: [
                _metric(
                  'Treninzi',
                  history['workouts'],
                  Icons.fitness_center,
                  _violet,
                ),
                _metric(
                  'Programi',
                  history['programs'],
                  Icons.playlist_add_check,
                  _green,
                ),
                _metric(
                  'Konsultacije',
                  history['consultations'],
                  Icons.event_available,
                  const Color(0xff3277d9),
                ),
                _metric(
                  'Uplate',
                  history['payments'],
                  Icons.payments,
                  const Color(0xffd87426),
                ),
                _metric(
                  'Ocjene',
                  history['ratings'],
                  Icons.star_outline,
                  _violet,
                ),
              ],
            ),
            const SizedBox(height: 20),
            Text(
              'Posljednje aktivnosti',
              style: Theme.of(context).textTheme.titleLarge,
            ),
            if ((history['recent'] as List).isEmpty)
              const ListTile(title: Text('Nema zabilježenih aktivnosti.')),
            for (final item in (history['recent'] as List).cast<Json>())
              ListTile(
                leading: Icon(kinds[(item['kind'] as int) - 1].$2),
                title: Text(
                  '${kinds[(item['kind'] as int) - 1].$1}: ${item['title']}',
                ),
                subtitle: Text(_slotTime(item['at'] as String)),
              ),
          ],
        ],
      ),
    );
  }
}

/// Adds an account, or edits the given one.
class _AccountForm extends StatefulWidget {
  const _AccountForm({required this.api, this.account});

  final Api api;
  final Json? account;

  @override
  State<_AccountForm> createState() => _AccountFormState();
}

class _AccountFormState extends State<_AccountForm> {
  final form = GlobalKey<FormState>();
  final username = TextEditingController();
  final password = TextEditingController();
  late final email = TextEditingController(text: widget.account?['email']);
  late final first = TextEditingController(text: widget.account?['firstName']);
  late final last = TextEditingController(text: widget.account?['lastName']);
  late String role = widget.account?['role'] as String? ?? 'Trainer';
  late int? specialty = widget.account?['specialtyId'] as int?;

  @override
  void dispose() {
    for (final controller in [username, password, email, first, last]) {
      controller.dispose();
    }
    super.dispose();
  }

  Widget field(
    TextEditingController controller,
    String label,
    int length,
    bool Function(String text) valid,
    String message, {
    bool obscure = false,
  }) => TextFormField(
    controller: controller,
    maxLength: length,
    obscureText: obscure,
    decoration: InputDecoration(labelText: label, counterText: ''),
    validator: (text) => valid(text!.trim()) ? null : message,
  );

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(widget.account == null ? 'Novi korisnik' : 'Uredi korisnika'),
    content: SizedBox(
      width: 420,
      child: SingleChildScrollView(
        child: Form(
          key: form,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              if (widget.account == null) ...[
                DropdownButtonFormField<String>(
                  initialValue: role,
                  decoration: const InputDecoration(labelText: 'Uloga'),
                  items: [
                    for (final option in ['Trainer', 'Member'])
                      DropdownMenuItem(
                        value: option,
                        child: Text(_roles[option]!),
                      ),
                  ],
                  onChanged: (value) => setState(() => role = value!),
                ),
                field(
                  username,
                  'Korisničko ime',
                  32,
                  RegExp(r'^[a-zA-Z0-9_.-]{3,32}$').hasMatch,
                  'Unesite 3–32 slova, broja ili znakova . _ -',
                ),
              ],
              field(
                first,
                'Ime',
                80,
                (text) => text.isNotEmpty,
                'Unesite ime.',
              ),
              field(
                last,
                'Prezime',
                80,
                (text) => text.isNotEmpty,
                'Unesite prezime.',
              ),
              field(
                email,
                'Email',
                254,
                RegExp(r'^[^\s@]+@[^\s@]+\.[^\s@]+$').hasMatch,
                'Unesite valjanu email adresu.',
              ),
              if (role == 'Trainer')
                _referenceChoice(
                  widget.api,
                  _specialtiesPath,
                  'Specijalnost',
                  specialty,
                  (value) => specialty = value,
                ),
              if (widget.account == null)
                TextFormField(
                  controller: password,
                  maxLength: 128,
                  obscureText: true,
                  decoration: const InputDecoration(
                    labelText: 'Početna lozinka',
                    counterText: '',
                  ),
                  validator: (text) => text!.length >= 12
                      ? null
                      : 'Unesite najmanje 12 znakova.',
                ),
            ],
          ),
        ),
      ),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Odustani'),
      ),
      FilledButton(
        onPressed: () {
          if (!form.currentState!.validate()) return;
          Navigator.pop(context, {
            if (widget.account == null) ...{
              'username': username.text.trim(),
              'password': password.text,
              'role': role,
            },
            'email': email.text.trim(),
            'firstName': first.text.trim(),
            'lastName': last.text.trim(),
            'specialtyId': role == 'Trainer' ? specialty : null,
          });
        },
        child: const Text('Sačuvaj'),
      ),
    ],
  );
}
