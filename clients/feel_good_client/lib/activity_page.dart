part of 'feel_good_client.dart';

const _activityPath = '/api/me/activity';
const _weekdays = ['Pon', 'Uto', 'Sri', 'Čet', 'Pet', 'Sub', 'Ned'];

String _localDay(Object? timestamp) =>
    _showDay(DateTime.parse(timestamp as String).toLocal());

class _ActivityPage extends StatefulWidget {
  const _ActivityPage({required this.api});

  final Api api;

  @override
  State<_ActivityPage> createState() => _ActivityPageState();
}

class _ActivityPageState extends State<_ActivityPage> {
  Json? summary;
  List<Json> active = [];
  List<Json> ended = [];
  List<Json> logs = [];
  int page = 1;
  int total = 0;
  int endedPage = 1;
  int endedTotal = 0;
  bool busy = false;
  String? error;

  @override
  void initState() {
    super.initState();
    _run(_load);
  }

  Future<void> _run(Future<void> Function() operation) async {
    if (busy) return;
    setState(() {
      busy = true;
      error = null;
    });
    try {
      await operation();
    } catch (failure) {
      if (mounted) error = _problemText(failure);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> _load({int nextPage = 1, int nextEnded = 1}) async {
    Future<Json> get(String path) =>
        widget.api.send('GET', '$_activityPath/$path');
    final responses = await Future.wait([
      get('summary?day=${_dateKey(DateTime.now())}'),
      get('enrollments?active=true&size=100'),
      get('enrollments?active=false&size=10&page=$nextEnded'),
      get('logs?page=$nextPage'),
    ]);
    if (!mounted) return;
    summary = responses[0];
    active = (responses[1]['items'] as List).cast<Json>();
    ended = (responses[2]['items'] as List).cast<Json>();
    endedTotal = responses[2]['total'] as int;
    logs = (responses[3]['items'] as List).cast<Json>();
    total = responses[3]['total'] as int;
    page = nextPage;
    endedPage = nextEnded;
  }

  Future<void> _log([Json? enrollment]) => _run(() async {
    if (await _logWorkout(
      context,
      widget.api,
      workoutId: enrollment?['contentId'] as int?,
      name: enrollment?['name'] as String?,
    ))
      await _load(nextEnded: endedPage);
  });

  Future<bool> _confirm(String question, String action) async =>
      await showDialog<bool>(
        context: context,
        builder: (context) => AlertDialog(
          title: Text(question),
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

  Future<void> _end(Json enrollment, int status) => _run(() async {
    final confirmed = status == 2
        ? await _confirm('Označiti program kao završen?', 'Završi')
        : await _confirm('Prekinuti program?', 'Prekini');
    if (!confirmed) return;
    await widget.api.send(
      'PUT',
      '$_activityPath/enrollments/${enrollment['id']}/status',
      {'status': status},
    );
    await _load(nextPage: page);
  });

  Future<void> _removeLog(int id) => _run(() async {
    if (!await _confirm('Obrisati aktivnost?', 'Obriši')) return;
    await widget.api.send('DELETE', '$_activityPath/logs/$id');
    await _load(
      nextPage: logs.length == 1 && page > 1 ? page - 1 : page,
      nextEnded: endedPage,
    );
  });

  Widget _pager(int number, int size, int count, void Function(int) open) =>
      Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          TextButton(
            onPressed: busy || number == 1 ? null : () => open(number - 1),
            child: const Text('Prethodna'),
          ),
          Text('Stranica $number'),
          TextButton(
            onPressed: busy || number * size >= count
                ? null
                : () => open(number + 1),
            child: const Text('Sljedeća'),
          ),
        ],
      );

  Widget _icon(Json enrollment) => _ContentImage(
    api: widget.api,
    nutrition: enrollment['kind'] == 2,
    id: enrollment['contentId'] as int,
    version: enrollment['imageUpdatedAt'] as String?,
  );

  @override
  Widget build(BuildContext context) {
    final titles = Theme.of(context).textTheme;
    return Scaffold(
      appBar: AppBar(title: const Text('Aktivnost')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          if (busy) const LinearProgressIndicator(),
          if (error case final message?)
            Text(
              message,
              style: TextStyle(color: Theme.of(context).colorScheme.error),
            ),
          if (widget.api.token == null)
            OutlinedButton(
              onPressed: () => Navigator.pop(context),
              child: const Text('Nazad na prijavu'),
            )
          else ...[
            Text('Ovaj mjesec', style: titles.headlineSmall),
            Card(
              child: ListTile(
                title: const Text('Završeni treninzi'),
                subtitle: Text(
                  '${summary?['monthMinutes'] ?? '–'} min · ${summary?['monthCalories'] ?? '–'} kcal',
                ),
                trailing: Text(
                  '${summary?['monthWorkouts'] ?? '–'}',
                  style: titles.titleLarge,
                ),
              ),
            ),
            if (summary != null)
              _WeekChart(days: (summary!['week'] as List).cast<Json>()),
            FilledButton.icon(
              onPressed: busy ? null : _log,
              icon: const Icon(Icons.add),
              label: const Text('Zabilježi aktivnost'),
            ),
            const SizedBox(height: 16),
            Text('Programi koje pratite', style: titles.titleLarge),
            if (!busy && active.isEmpty)
              const ListTile(
                title: Text('Nema aktivnih programa.'),
                subtitle: Text(
                  'Otvorite trening ili plan i odaberite Započni.',
                ),
              ),
            for (final item in active)
              Card(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    ListTile(
                      leading: _icon(item),
                      title: Text(item['name'] as String),
                      subtitle: Text('Od ${_localDay(item['startedAt'])}'),
                    ),
                    Wrap(
                      children: [
                        if (item['kind'] == 1)
                          TextButton(
                            onPressed: busy ? null : () => _log(item),
                            child: const Text('Zabilježi trening'),
                          ),
                        TextButton(
                          onPressed: busy ? null : () => _end(item, 2),
                          child: const Text('Završi'),
                        ),
                        TextButton(
                          onPressed: busy ? null : () => _end(item, 3),
                          child: const Text('Prekini'),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
            const SizedBox(height: 16),
            Text('Historija aktivnosti', style: titles.titleLarge),
            if (!busy && logs.isEmpty)
              const ListTile(title: Text('Nema zabilježenih aktivnosti.')),
            for (final log in logs)
              ListTile(
                title: Text(log['name'] as String),
                subtitle: Text(
                  [
                    _dayText(log['day']),
                    log['type'],
                    '${log['durationMinutes']} min',
                    if (log['calories'] != null) '${log['calories']} kcal',
                  ].join(' · '),
                ),
                trailing: IconButton(
                  tooltip: 'Obriši aktivnost',
                  icon: const Icon(Icons.delete_outline),
                  onPressed: busy ? null : () => _removeLog(log['id'] as int),
                ),
              ),
            if (total > 20)
              _pager(
                page,
                20,
                total,
                (next) =>
                    _run(() => _load(nextPage: next, nextEnded: endedPage)),
              ),
            if (ended.isNotEmpty) ...[
              const SizedBox(height: 16),
              Text('Raniji programi', style: titles.titleLarge),
              for (final item in ended)
                ListTile(
                  leading: _icon(item),
                  title: Text(item['name'] as String),
                  subtitle: Text(
                    '${item['status'] == 2 ? 'Završeno' : 'Prekinuto'} · '
                    '${_localDay(item['startedAt'])} – ${_localDay(item['endedAt'])}',
                  ),
                ),
              if (endedTotal > 10)
                _pager(
                  endedPage,
                  10,
                  endedTotal,
                  (next) => _run(() => _load(nextPage: page, nextEnded: next)),
                ),
            ],
          ],
        ],
      ),
    );
  }
}

/// Asks for the details and saves them. Returns whether anything was saved.
Future<bool> _logWorkout(
  BuildContext context,
  Api api, {
  int? workoutId,
  String? name,
  int? minutes,
  int? calories,
}) async {
  final entry = await showDialog<Json>(
    context: context,
    builder: (_) => _WorkoutLogForm(
      api: api,
      workoutId: workoutId,
      name: name,
      minutes: minutes,
      calories: calories,
    ),
  );
  if (entry == null) return false;
  await api.send('POST', '$_activityPath/logs', entry);
  return true;
}

class _WorkoutLogForm extends StatefulWidget {
  const _WorkoutLogForm({
    required this.api,
    this.workoutId,
    this.name,
    this.minutes,
    this.calories,
  });

  final Api api;
  final int? workoutId, minutes, calories;
  final String? name;

  @override
  State<_WorkoutLogForm> createState() => _WorkoutLogFormState();
}

class _WorkoutLogFormState extends State<_WorkoutLogForm> {
  final form = GlobalKey<FormState>();
  final name = TextEditingController();
  late final minutes = TextEditingController(text: widget.minutes?.toString());
  late final calories = TextEditingController(
    text: widget.calories?.toString(),
  );
  DateTime day = DateTime.now();
  int? type;

  @override
  void dispose() {
    name.dispose();
    minutes.dispose();
    calories.dispose();
    super.dispose();
  }

  String? _whole(String? text, int max) {
    final value = int.tryParse((text ?? '').trim());
    return value == null || value < 1 || value > max
        ? 'Unesite cijeli broj 1–$max.'
        : null;
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(widget.name ?? 'Zabilježi aktivnost'),
    content: SingleChildScrollView(
      child: Form(
        key: form,
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (widget.workoutId == null) ...[
              TextFormField(
                controller: name,
                maxLength: 120,
                decoration: const InputDecoration(
                  labelText: 'Naziv aktivnosti',
                ),
                validator: (text) =>
                    text!.trim().isEmpty ? 'Unesite naziv.' : null,
              ),
              _referenceChoice(
                widget.api,
                _workoutTypesPath,
                'Vrsta',
                type,
                (value) => type = value,
                required: true,
              ),
            ],
            TextFormField(
              controller: minutes,
              keyboardType: TextInputType.number,
              decoration: const InputDecoration(labelText: 'Trajanje (min)'),
              validator: (text) => _whole(text, 1440),
            ),
            TextFormField(
              controller: calories,
              keyboardType: TextInputType.number,
              decoration: const InputDecoration(
                labelText: 'Potrošnja (kcal)',
                helperText: 'Nije obavezno',
              ),
              validator: (text) =>
                  text!.trim().isEmpty ? null : _whole(text, 5000),
            ),
            TextButton.icon(
              icon: const Icon(Icons.calendar_today),
              label: Text(_showDay(day)),
              onPressed: () async {
                final selected = await showDatePicker(
                  context: context,
                  initialDate: day,
                  firstDate: DateTime(1900),
                  lastDate: DateTime.now(),
                );
                if (selected != null && mounted) setState(() => day = selected);
              },
            ),
          ],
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
            if (widget.workoutId != null)
              'workoutId': widget.workoutId
            else ...{
              'name': name.text.trim(),
              'typeId': type,
            },
            'day': _dateKey(day),
            'durationMinutes': int.parse(minutes.text.trim()),
            'calories': int.tryParse(calories.text.trim()),
          });
        },
        child: const Text('Sačuvaj'),
      ),
    ],
  );
}

class _WeekChart extends StatelessWidget {
  const _WeekChart({required this.days});

  final List<Json> days;

  @override
  Widget build(BuildContext context) {
    final minutes = [for (final day in days) day['minutes'] as int];
    final high = minutes.reduce((a, b) => a > b ? a : b);
    final theme = Theme.of(context);
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text('Ova sedmica (min)', style: theme.textTheme.titleMedium),
            const SizedBox(height: 12),
            Row(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                for (var index = 0; index < days.length; index++)
                  Expanded(
                    child: Tooltip(
                      message:
                          '${_dayText(days[index]['day'])}: ${minutes[index]} min · ${days[index]['calories']} kcal',
                      excludeFromSemantics: true,
                      child: Semantics(
                        label: '${_weekdays[index]}, ${minutes[index]} minuta',
                        excludeSemantics: true,
                        child: Column(
                          children: [
                            if (minutes[index] > 0)
                              Text(
                                '${minutes[index]}',
                                style: theme.textTheme.bodySmall,
                              ),
                            const SizedBox(height: 4),
                            Container(
                              width: 20,
                              height: minutes[index] == 0
                                  ? 0
                                  : 4 + 76 * minutes[index] / high,
                              decoration: BoxDecoration(
                                color: theme.colorScheme.primary,
                                borderRadius: const BorderRadius.vertical(
                                  top: Radius.circular(4),
                                ),
                              ),
                            ),
                            const Divider(height: 1),
                            const SizedBox(height: 4),
                            Text(
                              _weekdays[index],
                              style: theme.textTheme.bodySmall,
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
