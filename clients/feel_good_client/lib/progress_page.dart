part of 'feel_good_client.dart';

String _dateKey(DateTime date) => date.toIso8601String().split('T').first;

double? _decimal(String? text) {
  final normalized = (text ?? '').trim().replaceAll(',', '.');
  if (!RegExp(r'^\d+(\.\d{1,2})?$').hasMatch(normalized)) return null;
  return double.tryParse(normalized);
}

String? _checkDecimal(String? text, int min, int max) {
  final number = _decimal(text);
  return number == null || number < min || number > max
      ? 'Unesite $min–$max, do dvije decimale.'
      : null;
}

const _metrics = [
  (label: 'Kalorije', unit: 'kcal', min: 1, max: 10000),
  (label: 'Voda', unit: 'ml', min: 1, max: 10000),
  (label: 'Težina', unit: 'kg', min: 10, max: 500),
  (label: 'Struk', unit: 'cm', min: 10, max: 400),
  (label: 'Bokovi', unit: 'cm', min: 10, max: 400),
  (label: 'Prsa', unit: 'cm', min: 10, max: 400),
];

class _ProgressPage extends StatefulWidget {
  const _ProgressPage({required this.api, this.onSessionEnded});

  final Api api;

  /// Used when the page is a tab, which cannot be closed.
  final VoidCallback? onSessionEnded;

  @override
  State<_ProgressPage> createState() => _ProgressPageState();
}

class _ProgressPageState extends State<_ProgressPage> {
  Json? summary;
  List<Json> weights = [];
  List<Json> history = [];
  int page = 1;
  int total = 0;
  bool busy = false;
  String? error;
  static const _path = '/api/me/progress';

  @override
  void initState() {
    super.initState();
    _run(() => _load(1));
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

  Future<void> _load(int nextPage) async {
    final responses = await Future.wait([
      widget.api.send('GET', '$_path/summary?day=${_dateKey(DateTime.now())}'),
      widget.api.send('GET', '$_path?page=$nextPage'),
      widget.api.send('GET', '$_path?metric=3&size=14'),
    ]);
    if (!mounted) return;
    summary = responses.first;
    history = (responses[1]['items'] as List).cast<Json>();
    total = responses[1]['total'] as int;
    weights = (responses[2]['items'] as List).cast<Json>().reversed.toList();
    page = nextPage;
  }

  Future<void> _add() async {
    final entry = await showDialog<Json>(
      context: context,
      builder: (_) => const _ProgressForm(),
    );
    if (!mounted || entry == null) return;
    await _run(() async {
      await widget.api.send('POST', _path, entry);
      await _load(1);
    });
  }

  Future<void> _remove(int id) async {
    final confirm = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Obrisati zapis?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Odustani'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Obriši'),
          ),
        ],
      ),
    );
    if (!mounted || confirm != true) return;
    await _run(() async {
      await widget.api.send('DELETE', '$_path/$id');
      await _load(history.length == 1 && page > 1 ? page - 1 : page);
    });
  }

  @override
  Widget build(BuildContext context) {
    final weight = summary?['latestWeight'] as Json?;
    return Scaffold(
      appBar: AppBar(title: const Text('Napredak')),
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
              onPressed: widget.onSessionEnded ?? () => Navigator.pop(context),
              child: const Text('Nazad na prijavu'),
            )
          else ...[
            Text('Danas', style: Theme.of(context).textTheme.headlineSmall),
            Card(
              child: ListTile(
                title: const Text('Kalorije'),
                trailing: Text(
                  '${summary == null ? '–' : _number(summary!['calories'])} kcal',
                  style: Theme.of(context).textTheme.titleMedium,
                ),
              ),
            ),
            Card(
              child: ListTile(
                title: const Text('Voda'),
                trailing: Text(
                  '${summary == null ? '–' : _number(summary!['waterMl'])} ml',
                  style: Theme.of(context).textTheme.titleMedium,
                ),
              ),
            ),
            Card(
              child: ListTile(
                title: const Text('Posljednja zabilježena težina'),
                subtitle: Text(
                  weight == null
                      ? 'Nema zapisa'
                      : '${_number(weight['value'])} kg · BMI ${_number(weight['bmi'])}',
                ),
              ),
            ),
            FilledButton.icon(
              onPressed: busy ? null : _add,
              icon: const Icon(Icons.add),
              label: const Text('Dodaj zapis'),
            ),
            if (weights.isNotEmpty) _WeightChart(points: weights),
            const SizedBox(height: 16),
            Text('Historija', style: Theme.of(context).textTheme.titleLarge),
            if (!busy && history.isEmpty)
              const ListTile(title: Text('Nema zapisa.')),
            for (final entry in history)
              ListTile(
                title: Text(
                  '${_metrics[(entry['metric'] as int) - 1].label} · ${_number(entry['value'])} ${_metrics[(entry['metric'] as int) - 1].unit}',
                ),
                subtitle: Text(
                  '${_dayText(entry['day'])}${entry['bmi'] == null ? '' : ' · BMI ${_number(entry['bmi'])}'}',
                ),
                trailing: IconButton(
                  tooltip: 'Obriši zapis',
                  icon: const Icon(Icons.delete_outline),
                  onPressed: busy ? null : () => _remove(entry['id'] as int),
                ),
              ),
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                TextButton(
                  onPressed: busy || page == 1
                      ? null
                      : () => _run(() => _load(page - 1)),
                  child: const Text('Prethodna'),
                ),
                Text('Stranica $page'),
                TextButton(
                  onPressed: busy || page * 20 >= total
                      ? null
                      : () => _run(() => _load(page + 1)),
                  child: const Text('Sljedeća'),
                ),
              ],
            ),
          ],
        ],
      ),
    );
  }
}

class _ProgressForm extends StatefulWidget {
  const _ProgressForm();

  @override
  State<_ProgressForm> createState() => _ProgressFormState();
}

class _ProgressFormState extends State<_ProgressForm> {
  final form = GlobalKey<FormState>();
  final value = TextEditingController();
  final height = TextEditingController();
  DateTime day = DateTime.now();
  int metric = 1;

  @override
  void dispose() {
    value.dispose();
    height.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final type = _metrics[metric - 1];
    return AlertDialog(
      title: const Text('Dodaj zapis'),
      content: SingleChildScrollView(
        child: Form(
          key: form,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              DropdownButtonFormField<int>(
                initialValue: metric,
                decoration: const InputDecoration(labelText: 'Vrsta zapisa'),
                items: [
                  for (var index = 0; index < _metrics.length; index++)
                    DropdownMenuItem(
                      value: index + 1,
                      child: Text(_metrics[index].label),
                    ),
                ],
                onChanged: (selected) => setState(() {
                  metric = selected!;
                  value.clear();
                }),
              ),
              TextFormField(
                controller: value,
                decoration: InputDecoration(
                  labelText: 'Vrijednost (${type.unit})',
                ),
                keyboardType: const TextInputType.numberWithOptions(
                  decimal: true,
                ),
                validator: (text) => _checkDecimal(text, type.min, type.max),
              ),
              if (metric == 3)
                TextFormField(
                  controller: height,
                  decoration: const InputDecoration(labelText: 'Visina (cm)'),
                  keyboardType: const TextInputType.numberWithOptions(
                    decimal: true,
                  ),
                  validator: (text) => _checkDecimal(text, 50, 250),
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
                  if (selected != null && mounted)
                    setState(() => day = selected);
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
              'day': _dateKey(day),
              'metric': metric,
              'value': _decimal(value.text),
              if (metric == 3) 'heightCm': _decimal(height.text),
            });
          },
          child: const Text('Sačuvaj'),
        ),
      ],
    );
  }
}

class _WeightChart extends StatelessWidget {
  const _WeightChart({required this.points});

  final List<Json> points;

  @override
  Widget build(BuildContext context) {
    final values = points
        .map((point) => (point['value'] as num).toDouble())
        .toList();
    final low = values.reduce((a, b) => a < b ? a : b);
    final high = values.reduce((a, b) => a > b ? a : b);
    final color = Theme.of(context).colorScheme.primary;
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'Trend težine',
              style: Theme.of(context).textTheme.titleMedium,
            ),
            const SizedBox(height: 8),
            Text(
              '${_number(values.first)} → ${_number(values.last)} kg · ${points.length} zapisa',
            ),
            const SizedBox(height: 12),
            Semantics(
              image: true,
              label: 'Grafikon težine. Minimum $low, maksimum $high kilograma.',
              child: SizedBox(
                width: double.infinity,
                height: 110,
                child: CustomPaint(
                  painter: _WeightPainter(values, low - 1, high + 1, color),
                ),
              ),
            ),
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Text(_dayText(points.first['day'])),
                if (points.length > 1) Text(_dayText(points.last['day'])),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class _WeightPainter extends CustomPainter {
  _WeightPainter(this.values, this.low, this.high, this.color);
  final List<double> values;
  final double low;
  final double high;
  final Color color;

  @override
  void paint(Canvas canvas, Size size) {
    final guide = Paint()..color = color.withValues(alpha: .15);
    for (var i = 0; i <= 3; i++) {
      final y = size.height * i / 3;
      canvas.drawLine(Offset(0, y), Offset(size.width, y), guide);
    }
    final line = Path();
    final dots = <Offset>[];
    for (var i = 0; i < values.length; i++) {
      final x = values.length == 1
          ? size.width / 2
          : 5 + (size.width - 10) * i / (values.length - 1);
      final y = size.height * (1 - (values[i] - low) / (high - low));
      dots.add(Offset(x, y));
      if (i == 0) {
        line.moveTo(x, y);
      } else {
        line.lineTo(x, y);
      }
    }
    canvas.drawPath(
      line,
      Paint()
        ..color = color
        ..style = PaintingStyle.stroke
        ..strokeWidth = 2,
    );
    for (final dot in dots) {
      canvas.drawCircle(dot, 3, Paint()..color = color);
    }
  }

  @override
  bool shouldRepaint(covariant _WeightPainter oldDelegate) =>
      !listEquals(values, oldDelegate.values) || color != oldDelegate.color;
}
