part of 'feel_good_client.dart';

Future<void> _showCatalogDetails(
  BuildContext context, {
  required Api api,
  required int id,
  required bool nutrition,
  required bool canRate,
}) async {
  final data = await api.send(
    'GET',
    '/api/${nutrition ? 'nutrition-plans' : 'workouts'}/$id',
  );
  if (!context.mounted) return;
  final score = await showDialog<int>(
    context: context,
    builder: (context) => AlertDialog(
      title: Text(data['name'] as String),
      content: SingleChildScrollView(
        child: Text(
          nutrition
              ? "${data['durationDays']} dana · ${data['dailyCalories']} kcal dnevno\n\n${data['description']}\n\nObroci\n${data['mealSchedule']}"
              : "${data['durationMinutes']} min\n\n${data['description']}",
        ),
      ),
      actions: [
        if (canRate)
          PopupMenuButton<int>(
            tooltip: 'Ocijeni sadržaj',
            child: const Padding(
              padding: EdgeInsets.all(10),
              child: Text('Ocijeni'),
            ),
            onSelected: (value) => Navigator.of(context).pop(value),
            itemBuilder: (_) => [
              for (var score = 1; score <= 5; score++)
                PopupMenuItem(value: score, child: Text('$score / 5')),
            ],
          ),
        TextButton(
          onPressed: () => Navigator.pop(context),
          child: const Text('Nazad'),
        ),
      ],
    ),
  );
  if (score == null) return;
  await api.send(
    'PUT',
    '/api/me/recommendations/ratings/${nutrition ? 'Nutrition' : 'Workout'}/$id',
    {'score': score},
  );
  if (context.mounted) {
    ScaffoldMessenger.of(
      context,
    ).showSnackBar(const SnackBar(content: Text('Ocjena je sačuvana.')));
  }
}

class _RecommendationsPage extends StatefulWidget {
  const _RecommendationsPage({required this.api});
  final Api api;

  @override
  State<_RecommendationsPage> createState() => _RecommendationsPageState();
}

class _RecommendationsPageState extends State<_RecommendationsPage> {
  static const route = '/api/me/recommendations';
  final interests = TextEditingController();
  List<Json> results = [];
  bool busy = false;
  String? error;

  @override
  void initState() {
    super.initState();
    run(() => load(fill: true));
  }

  @override
  void dispose() {
    interests.dispose();
    super.dispose();
  }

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

  Future<void> load({bool fill = false}) async {
    final response = await widget.api.send('GET', route);
    if (!mounted) return;
    if (fill) interests.text = response['interests'] as String? ?? '';
    results = (response['items'] as List).cast<Json>();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Preporuke')),
    body: Center(
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: 740),
        child: ListView(
          padding: const EdgeInsets.all(20),
          children: [
            TextField(
              controller: interests,
              maxLength: 400,
              enabled: !busy,
              decoration: const InputDecoration(
                labelText: 'Moji interesi',
                hintText: 'Npr. mobilnost, povrće, snaga',
              ),
            ),
            FilledButton(
              onPressed: busy || widget.api.token == null
                  ? null
                  : () => run(() async {
                      await widget.api.send('PUT', '$route/interests', {
                        'interests': interests.text,
                      });
                      await load();
                    }),
              child: const Text('Sačuvaj i osvježi preporuke'),
            ),
            if (busy) const LinearProgressIndicator(),
            if (error case final message?)
              Text(
                message,
                style: TextStyle(color: Theme.of(context).colorScheme.error),
              ),
            if (!busy && results.isEmpty)
              const ListTile(title: Text('Nema objavljenih preporuka.')),
            for (final item in results)
              Card(
                child: ListTile(
                  leading: Icon(
                    item['kind'] == 2
                        ? Icons.restaurant_menu
                        : Icons.fitness_center,
                  ),
                  title: Text(item['name'] as String),
                  subtitle: Text(item['reason'] as String),
                  onTap: busy
                      ? null
                      : () => run(() async {
                          await _showCatalogDetails(
                            context,
                            api: widget.api,
                            id: item['id'] as int,
                            nutrition: item['kind'] == 2,
                            canRate: true,
                          );
                          if (mounted) await load();
                        }),
                ),
              ),
          ],
        ),
      ),
    ),
  );
}
