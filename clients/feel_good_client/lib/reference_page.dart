part of 'feel_good_client.dart';

const _workoutTypesPath = '/api/reference-data/WorkoutTypes';
const _dietTypesPath = '/api/reference-data/DietTypes';
const _goalsPath = '/api/reference-data/Goals';
const _specialtiesPath = '/api/reference-data/Specialties';
const _bmiEffects = [
  'Bez uticaja',
  'Preporuči uz povišen BMI',
  'Preporuči uz nizak BMI',
];

/// Loads the entries of a list that administrators maintain.
class _References extends StatefulWidget {
  const _References({
    super.key,
    required this.api,
    required this.path,
    required this.builder,
  });

  final Api api;
  final String path;

  /// Gets null while the entries are loading.
  final Widget Function(List<Json>? entries) builder;

  @override
  State<_References> createState() => _ReferencesState();
}

class _ReferencesState extends State<_References> {
  List<Json>? entries;
  String? error;

  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() async {
    if (error != null) setState(() => error = null);
    try {
      final result = await widget.api.all(widget.path);
      if (mounted) setState(() => entries = result);
    } catch (failure) {
      if (mounted) setState(() => error = failure.toString());
    }
  }

  @override
  Widget build(BuildContext context) => error == null
      ? widget.builder(entries)
      : TextButton.icon(
          onPressed: load,
          icon: const Icon(Icons.refresh),
          label: Text('$error Pokušajte ponovo.'),
        );
}

/// A form field for choosing one entry of a maintained list.
Widget _referenceChoice(
  Api api,
  String path,
  String label,
  int? value,
  ValueChanged<int?>? onChanged, {
  bool required = false,
}) => _References(
  api: api,
  path: path,
  builder: (entries) => DropdownButtonFormField<int?>(
    // A new key applies the value again once the entries are there.
    key: ValueKey(entries == null),
    initialValue: entries?.any((entry) => entry['id'] == value) == true
        ? value
        : null,
    isExpanded: true,
    decoration: InputDecoration(
      labelText: label,
      helperText: entries == null ? 'Učitavanje…' : null,
    ),
    items: [
      if (!required)
        const DropdownMenuItem(value: null, child: Text('Nije odabrano')),
      for (final entry in entries ?? const <Json>[])
        DropdownMenuItem(
          value: entry['id'] as int,
          child: Text(entry['name'] as String),
        ),
    ],
    onChanged: entries == null ? null : onChanged,
    validator: (value) => entries == null
        ? 'Sačekajte da se podaci učitaju.'
        : required && value == null
        ? 'Odaberite jednu opciju.'
        : null,
  ),
);

/// Administration of the lists used in forms and filters.
class _AdminReferences extends StatefulWidget {
  const _AdminReferences({required this.api});

  final Api api;

  @override
  State<_AdminReferences> createState() => _AdminReferencesState();
}

class _AdminReferencesState extends State<_AdminReferences>
    with _Running<_AdminReferences> {
  static const lists = [
    ('Vrste treninga', _workoutTypesPath),
    ('Vrste ishrane', _dietTypesPath),
    ('Ciljevi', _goalsPath),
    ('Specijalnosti trenera', _specialtiesPath),
  ];

  final search = TextEditingController();
  List<Json> entries = [];
  int list = 0;
  int page = 1;
  int total = 0;

  String get path => lists[list].$2;

  /// Recommendations compare these lists with the member's BMI.
  bool get bmi => path == _workoutTypesPath || path == _goalsPath;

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
    final term = Uri.encodeQueryComponent(search.text.trim());
    final result = await widget.api.send(
      'GET',
      '$path?search=$term&page=$number',
    );
    if (!mounted) return;
    entries = (result['items'] as List).cast<Json>();
    total = result['total'] as int;
    page = number;
  }

  Future<void> edit([Json? entry]) => run(() async {
    final data = await showDialog<Json>(
      context: context,
      builder: (_) => _ReferenceForm(entry: entry, bmi: bmi),
    );
    if (data == null) return;
    await widget.api.send(
      entry == null ? 'POST' : 'PUT',
      entry == null ? path : '$path/${entry['id']}',
      data,
    );
    await load(entry == null ? 1 : page);
  });

  Future<void> remove(Json entry) => run(() async {
    if (!await _confirm(
      context,
      'Obrisati stavku?',
      '„${entry['name']}“ se više neće moći odabrati.',
      'Obriši',
    ))
      return;
    await widget.api.send('DELETE', '$path/${entry['id']}');
    await load(entries.length == 1 && page > 1 ? page - 1 : page);
  });

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Šifarnici')),
    body: Padding(
      padding: const EdgeInsets.all(20),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          ...progress,
          Wrap(
            spacing: 8,
            children: [
              for (final (index, (label, _)) in lists.indexed)
                ChoiceChip(
                  label: Text(label),
                  selected: list == index,
                  onSelected: busy
                      ? null
                      : (_) => run(() async {
                          list = index;
                          entries = [];
                          search.clear();
                          await load(1);
                        }),
                ),
            ],
          ),
          Row(
            children: [
              Expanded(
                child: TextField(
                  controller: search,
                  maxLength: 80,
                  decoration: const InputDecoration(
                    labelText: 'Pretraži po nazivu',
                    counterText: '',
                  ),
                  onSubmitted: (_) => run(() => load(1)),
                ),
              ),
              const SizedBox(width: 12),
              OutlinedButton(
                onPressed: busy ? null : () => run(() => load(1)),
                child: const Text('Pretraži'),
              ),
              const SizedBox(width: 12),
              FilledButton.icon(
                onPressed: busy ? null : edit,
                icon: const Icon(Icons.add),
                label: const Text('Nova stavka'),
              ),
            ],
          ),
          const SizedBox(height: 12),
          Expanded(
            child: ListView(
              children: [
                if (entries.isEmpty && !busy)
                  const ListTile(title: Text('Nema stavki za prikaz.')),
                for (final entry in entries)
                  Card(
                    child: ListTile(
                      title: Text(entry['name'] as String),
                      subtitle: entry['removable'] == true && !bmi
                          ? null
                          : Text(
                              [
                                if (bmi) _bmiEffects[entry['bmiEffect'] as int],
                                if (entry['removable'] != true)
                                  'U upotrebi ili zadana, ne može se obrisati',
                              ].join(' · '),
                            ),
                      trailing: Wrap(
                        children: [
                          TextButton(
                            onPressed: busy ? null : () => edit(entry),
                            child: const Text('Uredi'),
                          ),
                          TextButton(
                            onPressed: busy || entry['removable'] != true
                                ? null
                                : () => remove(entry),
                            child: const Text('Obriši'),
                          ),
                        ],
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
              Text('Stranica $page · $total stavki'),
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

class _ReferenceForm extends StatefulWidget {
  const _ReferenceForm({this.entry, required this.bmi});

  final Json? entry;
  final bool bmi;

  @override
  State<_ReferenceForm> createState() => _ReferenceFormState();
}

class _ReferenceFormState extends State<_ReferenceForm> {
  final form = GlobalKey<FormState>();
  late final name = TextEditingController(
    text: widget.entry?['name'] as String?,
  );
  late int effect = widget.entry?['bmiEffect'] as int? ?? 0;

  @override
  void dispose() {
    name.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(widget.entry == null ? 'Nova stavka' : 'Uredi stavku'),
    content: SizedBox(
      width: 420,
      child: Form(
        key: form,
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            TextFormField(
              controller: name,
              maxLength: 80,
              autofocus: true,
              decoration: const InputDecoration(labelText: 'Naziv'),
              validator: (text) =>
                  text!.trim().isEmpty ? 'Unesite naziv.' : null,
            ),
            if (widget.bmi)
              DropdownButtonFormField<int>(
                initialValue: effect,
                isExpanded: true,
                decoration: const InputDecoration(
                  labelText: 'Uticaj na preporuke',
                ),
                items: [
                  for (final (index, label) in _bmiEffects.indexed)
                    DropdownMenuItem(value: index, child: Text(label)),
                ],
                onChanged: (value) => effect = value!,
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
            'name': name.text.trim(),
            if (widget.bmi) 'bmiEffect': effect,
          });
        },
        child: const Text('Sačuvaj'),
      ),
    ],
  );
}
