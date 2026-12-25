part of 'feel_good_client.dart';

const _difficulties = ['Početni', 'Srednji', 'Napredni'];

/// The API numbers its options from 1.
String? _option(List<String> options, Object? value) =>
    value is int && value >= 1 && value <= options.length
    ? options[value - 1]
    : null;

String _amount(Object? value) =>
    (value as num).toString().replaceFirst(RegExp(r'\.0$'), '');

String _contentSummary(Json item, bool nutrition) => [
  if (nutrition) ...[
    item['dietType'] as String,
    '${item['durationDays']} dana',
    '${item['dailyCalories']} kcal/dan',
  ] else ...[
    item['type'] as String,
    '${item['durationMinutes']} min',
    ?_option(_difficulties, item['difficulty']),
  ],
  ?(item['goal'] as String?),
  if (item['premium'] == true) 'Premium',
].join(' · ');

String _contentStats(Json item) => [
  'Upisano: ${item['enrolled']}',
  if (item['rating'] case final num rating)
    'Ocjena: ${rating.toStringAsFixed(1).replaceFirst('.', ',')} / 5'
  else
    'Bez ocjena',
].join(' · ');

String _contentDetails(Json data, bool nutrition) {
  final meals = nutrition ? (data['meals'] as List).cast<Json>() : <Json>[];
  return [
    _contentSummary(data, nutrition),
    _contentStats(data),
    if (data['calories'] != null)
      'Procijenjena potrošnja: ${data['calories']} kcal',
    if (data['locked'] == true)
      '\nDetalji su dostupni uz Premium članarinu.'
    else
      '\n${data['description']}',
    if (nutrition && data['locked'] != true)
      '\nObroci\n${data['mealSchedule']}',
    if (meals.isNotEmpty) '\nNutritivne vrijednosti',
    for (final meal in meals)
      '${meal['name']}\n${meal['calories']} kcal · proteini ${_amount(meal['proteinG'])} g · '
          'ugljikohidrati ${_amount(meal['carbsG'])} g · masti ${_amount(meal['fatG'])} g',
  ].join('\n');
}

Widget _choice(
  String label,
  List<String> options,
  int? value,
  ValueChanged<int?>? onChanged, {
  bool required = false,
}) => DropdownButtonFormField<int?>(
  initialValue: value,
  isExpanded: true,
  decoration: InputDecoration(labelText: label),
  items: [
    if (!required)
      const DropdownMenuItem(value: null, child: Text('Nije odabrano')),
    for (var index = 0; index < options.length; index++)
      DropdownMenuItem(value: index + 1, child: Text(options[index])),
  ],
  onChanged: onChanged,
  validator: (value) =>
      required && value == null ? 'Odaberite jednu opciju.' : null,
);

Widget _catalogFilters(_CatalogState state, {bool singleRow = false}) {
  Widget filter(String key, String all, List<(int, String)> options) =>
      _filterBox(
        DropdownButton<int>(
          isDense: true,
          value: options.any((option) => option.$1 == state.filters[key])
              ? state.filters[key]
              : 0,
          items: [
            DropdownMenuItem(value: 0, child: Text(all)),
            for (final (id, name) in options)
              DropdownMenuItem(value: id, child: Text(name)),
          ],
          onChanged: state.busy
              ? null
              : (value) => state.attempt(() async {
                  state.filters[key] = value!;
                  await state.load(1);
                }),
        ),
      );
  Widget references(String key, String all, String path) => _References(
    // Load again when the administrator returns from editing the entries.
    key: ValueKey('$path ${state.statsVersion}'),
    api: state.api,
    path: path,
    builder: (entries) => filter(key, all, [
      for (final entry in entries ?? const <Json>[])
        (entry['id'] as int, entry['name'] as String),
    ]),
  );
  final choices = [
    if (state.nutrition)
      references('dietTypeId', 'Sve vrste ishrane', _dietTypesPath)
    else ...[
      references('typeId', 'Sve vrste', _workoutTypesPath),
      filter('difficulty', 'Svi nivoi', [
        for (final (index, name) in _difficulties.indexed) (index + 1, name),
      ]),
    ],
    references('goalId', 'Svi ciljevi', _goalsPath),
  ];
  return singleRow
      ? SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          child: Row(spacing: 8, children: choices),
        )
      : Wrap(spacing: 12, runSpacing: 8, children: choices);
}

Widget _filterBox(DropdownButton<int> filter) => DecoratedBox(
  decoration: BoxDecoration(
    color: Colors.white,
    border: Border.all(color: const Color(0xffc9cfda)),
    borderRadius: BorderRadius.circular(10),
  ),
  child: Padding(
    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
    child: DropdownButtonHideUnderline(child: filter),
  ),
);

class _MealFields {
  _MealFields([Json? meal])
    : name = TextEditingController(text: meal?['name'] as String?),
      calories = TextEditingController(text: meal?['calories']?.toString()),
      protein = TextEditingController(text: _text(meal?['proteinG'])),
      carbs = TextEditingController(text: _text(meal?['carbsG'])),
      fat = TextEditingController(text: _text(meal?['fatG']));

  static String? _text(Object? value) => value == null ? null : _amount(value);

  final TextEditingController name, calories, protein, carbs, fat;

  Json toJson() => {
    'name': name.text.trim(),
    'calories': int.parse(calories.text.trim()),
    'proteinG': _decimal(protein.text),
    'carbsG': _decimal(carbs.text),
    'fatG': _decimal(fat.text),
  };

  void dispose() {
    for (final controller in [name, calories, protein, carbs, fat]) {
      controller.dispose();
    }
  }

  Widget build(VoidCallback remove) {
    Widget number(
      TextEditingController controller,
      String label, {
      bool whole = false,
    }) => Expanded(
      child: TextFormField(
        controller: controller,
        keyboardType: TextInputType.numberWithOptions(decimal: !whole),
        decoration: InputDecoration(labelText: label, errorMaxLines: 3),
        validator: (text) {
          if (!whole) return _checkDecimal(text, 0, 500);
          final value = int.tryParse((text ?? '').trim());
          return value == null || value < 0 || value > 5000
              ? 'Unesite 0–5000.'
              : null;
        },
      ),
    );
    return Column(
      key: ObjectKey(this),
      children: [
        Row(
          children: [
            Expanded(
              child: TextFormField(
                controller: name,
                maxLength: 120,
                decoration: const InputDecoration(
                  labelText: 'Naziv obroka',
                  counterText: '',
                ),
                validator: (text) =>
                    text!.trim().isEmpty ? 'Unesite naziv obroka.' : null,
              ),
            ),
            IconButton(
              tooltip: 'Ukloni obrok',
              onPressed: remove,
              icon: const Icon(Icons.delete_outline),
            ),
          ],
        ),
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            number(calories, 'kcal', whole: true),
            const SizedBox(width: 8),
            number(protein, 'Proteini (g)'),
            const SizedBox(width: 8),
            number(carbs, 'Ugljikoh. (g)'),
            const SizedBox(width: 8),
            number(fat, 'Masti (g)'),
          ],
        ),
        const SizedBox(height: 12),
      ],
    );
  }
}
