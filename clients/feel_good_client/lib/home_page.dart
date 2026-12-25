part of 'feel_good_client.dart';

/// The member's day at a glance, shown first after signing in.
class _HomeOverview extends StatefulWidget {
  const _HomeOverview({
    required this.api,
    required this.version,
    required this.open,
  });

  final Api api;

  /// A new value reloads the overview.
  final int version;
  final Future<void> Function(Widget page) open;

  @override
  State<_HomeOverview> createState() => _HomeOverviewState();
}

class _HomeOverviewState extends State<_HomeOverview> with _Running {
  Json? home;
  List<Json> recommendations = [];

  @override
  void initState() {
    super.initState();
    run(load);
  }

  @override
  void didUpdateWidget(_HomeOverview old) {
    super.didUpdateWidget(old);
    if (old.version != widget.version) run(load);
  }

  Future<void> load() async {
    if (widget.api.token == null) return;
    final [overview, suggested] = await Future.wait([
      widget.api.send('GET', '/api/me/home?day=${_dateKey(DateTime.now())}'),
      widget.api.send('GET', '/api/me/recommendations'),
    ]);
    if (!mounted) return;
    home = overview;
    recommendations = (suggested['items'] as List).cast<Json>();
  }

  String number(num value) => value
      .toStringAsFixed(value == value.roundToDouble() ? 0 : 1)
      .replaceAll('.', ',');

  Widget tile(IconData icon, String label, String value, [String? note]) =>
      Card(
        child: ListTile(
          leading: Icon(icon),
          title: Text(label),
          subtitle: note == null ? null : Text(note),
          trailing: Text(value, style: Theme.of(context).textTheme.titleMedium),
          onTap: () => widget.open(_ProgressPage(api: widget.api)),
        ),
      );

  Widget heading(String text) => Padding(
    padding: const EdgeInsets.fromLTRB(4, 16, 4, 4),
    child: Text(text, style: Theme.of(context).textTheme.titleLarge),
  );

  @override
  Widget build(BuildContext context) {
    final data = home;
    final weight = data?['latestWeight'] as Json?;
    final change = data?['weightChange'] as num?;
    final water = data?['waterMl'] as num? ?? 0;
    return ListView(
      children: [
        ...progress,
        if (data != null) ...[
          heading('Danas'),
          tile(
            Icons.local_fire_department_outlined,
            'Kalorije',
            '${number(data['calories'] as num)} kcal',
          ),
          tile(
            Icons.water_drop_outlined,
            'Voda',
            '${number(water)} ml',
            'Čaše od 250 ml: ${number(water / 250)}',
          ),
          tile(
            Icons.monitor_weight_outlined,
            'Težina',
            weight == null ? '–' : '${number(weight['value'] as num)} kg',
            weight == null
                ? 'Nema zapisa'
                : 'BMI ${number(weight['bmi'] as num)}${change == null ? '' : ' · ovaj mjesec ${change > 0
                            ? '+'
                            : change < 0
                            ? '−'
                            : ''}${number(change.abs())} kg'}',
          ),
          _WaterChart(days: (data['water'] as List).cast<Json>()),
          heading('Nadolazeće konsultacije'),
          if ((data['consultations'] as List).isEmpty)
            const ListTile(title: Text('Nemate zakazanih konsultacija.')),
          for (final item in (data['consultations'] as List).cast<Json>())
            Card(
              child: ListTile(
                leading: const Icon(Icons.event_available),
                title: Text(item['trainer'] as String),
                subtitle: Text(
                  '${_slotTime(item['startsAt'] as String)} · ${_bookingStatuses[(item['status'] as int) - 1]}',
                ),
                onTap: () => widget.open(
                  _ConsultationsPage(api: widget.api, admin: false),
                ),
              ),
            ),
          if (recommendations.isNotEmpty) heading('Preporučeno za vas'),
          for (final item in recommendations)
            Card(
              child: ListTile(
                leading: _ContentImage(
                  api: widget.api,
                  nutrition: item['kind'] == 2,
                  id: item['id'] as int,
                  version: item['imageUpdatedAt'] as String?,
                ),
                title: Text(
                  '${item['name']}${item['premium'] == true ? ' · Premium' : ''}',
                ),
                subtitle: Text(item['reason'] as String),
                onTap: busy
                    ? null
                    : () => run(() async {
                        final changed = await _showCatalogDetails(
                          context,
                          api: widget.api,
                          id: item['id'] as int,
                          nutrition: item['kind'] == 2,
                          member: true,
                        );
                        if (changed) await load();
                      }),
              ),
            ),
        ],
      ],
    );
  }
}

class _WaterChart extends StatelessWidget {
  const _WaterChart({required this.days});

  final List<Json> days;

  @override
  Widget build(BuildContext context) {
    const plot = 72.0;
    final theme = Theme.of(context);
    final values = [for (final day in days) (day['value'] as num).toDouble()];
    final high = values.reduce((a, b) => a > b ? a : b);
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'Voda u posljednjih 7 dana (ml)',
              style: theme.textTheme.titleMedium,
            ),
            const SizedBox(height: 12),
            if (high == 0)
              const Text('Nema zapisa.')
            else
              Row(
                crossAxisAlignment: CrossAxisAlignment.end,
                children: [
                  for (final (index, day) in days.indexed)
                    Expanded(
                      child: Column(
                        children: [
                          Text(
                            values[index] == 0
                                ? ''
                                : values[index].toStringAsFixed(0),
                            style: theme.textTheme.labelSmall,
                          ),
                          const SizedBox(height: 2),
                          Container(
                            width: 18,
                            height: values[index] == 0
                                ? 0
                                : 4 + (plot - 4) * values[index] / high,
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
                            _weekdays[DateTime.parse(
                                  day['day'] as String,
                                ).weekday -
                                1],
                            style: theme.textTheme.labelSmall,
                          ),
                        ],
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
