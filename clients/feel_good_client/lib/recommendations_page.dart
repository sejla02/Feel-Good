part of 'feel_good_client.dart';

enum _DetailsAction { start, log, premium }

/// Returns whether the member rated or started the content.
Future<bool> _showCatalogDetails(
  BuildContext context, {
  required Api api,
  required int id,
  required bool nutrition,
  required bool member,
}) async {
  final kind = nutrition ? 'Nutrition' : 'Workout';
  final [data, ...enrollments] = await Future.wait([
    api.send('GET', '/api/${nutrition ? 'nutrition-plans' : 'workouts'}/$id'),
    if (member)
      api.send(
        'GET',
        '$_activityPath/enrollments?active=true&kind=$kind&contentId=$id',
      ),
  ]);
  if (!context.mounted) return false;
  final following = member && enrollments.single['total'] as int > 0;
  // An int is a rating.
  final choice = await showDialog<Object>(
    context: context,
    builder: (context) => AlertDialog(
      title: Text(data['name'] as String),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (data['imageUpdatedAt'] case final String version)
              Padding(
                padding: const EdgeInsets.only(bottom: 12),
                child: _ContentImage(
                  api: api,
                  nutrition: nutrition,
                  id: id,
                  version: version,
                  width: 320,
                  height: 180,
                ),
              ),
            Text(
              '${_contentDetails(data, nutrition)}${following ? '\n\nPratite ovaj program.' : ''}',
            ),
          ],
        ),
      ),
      actions: [
        if (member && data['locked'] != true)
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
        if (member && !following && data['locked'] == true)
          FilledButton(
            onPressed: () => Navigator.pop(context, _DetailsAction.premium),
            child: const Text('Članarina'),
          )
        else if (member && !following)
          FilledButton(
            onPressed: () => Navigator.pop(context, _DetailsAction.start),
            child: const Text('Započni'),
          ),
        if (following && !nutrition)
          FilledButton(
            onPressed: () => Navigator.pop(context, _DetailsAction.log),
            child: const Text('Zabilježi'),
          ),
      ],
    ),
  );
  if (choice == null || !context.mounted) return false;
  final String message;
  switch (choice) {
    case _DetailsAction.premium:
      await Navigator.of(context).push(
        MaterialPageRoute<void>(builder: (_) => _MembershipPage(api: api)),
      );
      return true;
    case _DetailsAction.start:
      await api.send('POST', '$_activityPath/enrollments', {
        'kind': nutrition ? 2 : 1,
        'contentId': id,
      });
      message = 'Program je dodan u Aktivnost.';
    case _DetailsAction.log:
      final saved = await _logWorkout(
        context,
        api,
        workoutId: id,
        name: data['name'] as String,
        minutes: data['durationMinutes'] as int,
        calories: data['calories'] as int?,
      );
      if (!saved) return false;
      message = 'Trening je zabilježen.';
    default:
      await api.send('PUT', '/api/me/recommendations/ratings/$kind/$id', {
        'score': choice,
      });
      message = 'Ocjena je sačuvana.';
  }
  if (context.mounted) {
    ScaffoldMessenger.of(
      context,
    ).showSnackBar(SnackBar(content: Text(message)));
  }
  return true;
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
  bool enabled = true;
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
      if (mounted) error = _problemText(failure);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> load({bool fill = false}) async {
    final response = await widget.api.send('GET', route);
    if (!mounted) return;
    if (fill) interests.text = response['interests'] as String? ?? '';
    enabled = response['enabled'] != false;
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
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 12),
              child: Text(
                'Preporuke koriste interese, cilj iz profila, posljednju zabilježenu težinu, aktivnosti i ocjene.',
              ),
            ),
            if (!busy && results.isEmpty)
              ListTile(
                title: Text(
                  enabled
                      ? 'Nema objavljenih preporuka.'
                      : 'Preporuke su trenutno isključene.',
                ),
              ),
            for (final item in results)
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
                          await _showCatalogDetails(
                            context,
                            api: widget.api,
                            id: item['id'] as int,
                            nutrition: item['kind'] == 2,
                            member: true,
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
