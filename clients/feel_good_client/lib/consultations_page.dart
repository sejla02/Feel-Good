part of 'feel_good_client.dart';

const _bookingStatuses = [
  'Na čekanju',
  'Potvrđena',
  'Odbijena',
  'Otkazana',
  'Završena',
];
const _consultations = '/api/consultations';

String _slotTime(String raw) {
  final local = DateTime.parse(raw).toLocal();
  final time = TimeOfDay.fromDateTime(local);
  return '${_showDay(local)} · ${time.hour.toString().padLeft(2, '0')}:${time.minute.toString().padLeft(2, '0')}';
}

/// When the local day begins, as a UTC time for the server.
String _dayStart(DateTime day, int later) =>
    DateTime(day.year, day.month, day.day + later).toUtc().toIso8601String();

class _ConsultationsPage extends StatefulWidget {
  const _ConsultationsPage({
    required this.api,
    required this.admin,
    this.trainer = false,
    this.onLogout,
  });

  final Api api;
  final bool admin;
  final bool trainer;
  final VoidCallback? onLogout;

  @override
  State<_ConsultationsPage> createState() => _ConsultationsPageState();
}

class _ConsultationsPageState extends State<_ConsultationsPage> {
  bool get staff => widget.admin || widget.trainer;
  final search = TextEditingController();
  bool bookings = false;
  bool busy = false;
  List<Json> items = [];
  int page = 1;
  int total = 0;
  int? status;
  DateTime? day;
  String? error;

  @override
  void initState() {
    super.initState();
    bookings = staff;
    run(() => load(1));
  }

  @override
  void dispose() {
    search.dispose();
    super.dispose();
  }

  Future<void> run(Future<void> Function() operation) async {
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

  Future<void> load(int nextPage) async {
    final query = Uri(
      queryParameters: {
        'page': '$nextPage',
        'search': search.text.trim(),
        if (bookings && status != null) 'status': '$status',
        if (bookings && day != null) ...{
          'from': _dayStart(day!, 0),
          'to': _dayStart(day!, 1),
        },
      },
    ).query;
    final route = bookings ? 'bookings' : 'slots';
    final result = await widget.api.send(
      'GET',
      '$_consultations/$route?$query',
    );
    if (!mounted) return;
    items = (result['items'] as List).cast<Json>();
    total = result['total'] as int;
    page = nextPage;
  }

  void switchView(bool showBookings) => run(() async {
    bookings = showBookings;
    items = [];
    total = 0;
    page = 1;
    search.clear();
    await load(1);
  });

  Future<void> createSlot() async {
    await run(() async {
      final result = await widget.api.send('GET', '$_consultations/trainers');
      if (!mounted) return;
      final trainers = (result['items'] as List).cast<Json>();
      if (trainers.isEmpty) throw const ApiException('Nema aktivnih trenera.');
      final input = await showDialog<Json>(
        context: context,
        builder: (_) => _SlotForm(trainers: trainers),
      );
      if (!mounted || input == null) return;
      await widget.api.send('POST', '$_consultations/slots', input);
      bookings = false;
      search.clear();
      await load(1);
    });
  }

  Future<void> moveSlot(Json slot) => run(() async {
    final input = await showDialog<Json>(
      context: context,
      builder: (_) => _SlotForm(trainers: const [], slot: slot),
    );
    if (input == null) return;
    await widget.api.send('PUT', '$_consultations/slots/${slot['id']}', input);
    await load(page);
  });

  Future<void> deleteSlot(Json slot) => run(() async {
    if (!await confirm(
      'Obrisati termin?',
      "${slot['trainer']} · ${_slotTime(slot['startsAt'] as String)}",
    ))
      return;
    await widget.api.send('DELETE', '$_consultations/slots/${slot['id']}');
    await load(items.length == 1 && page > 1 ? page - 1 : page);
  });

  Future<void> book(Json slot) async {
    final confirmed = await confirm(
      'Rezervisati termin?',
      "${slot['trainer']} · ${_slotTime(slot['startsAt'] as String)}",
    );
    if (!mounted || !confirmed) return;
    await run(() async {
      await widget.api.send('POST', '$_consultations/bookings', {
        'slotId': slot['id'],
      });
      bookings = true;
      search.clear();
      await load(1);
    });
  }

  Future<bool> confirm(String title, String text) async =>
      await showDialog<bool>(
        context: context,
        builder: (context) => AlertDialog(
          title: Text(title),
          content: Text(text),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(context, false),
              child: const Text('Nazad'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(context, true),
              child: const Text('Potvrdi'),
            ),
          ],
        ),
      ) ??
      false;

  Future<void> transition(int id, int next, String label) async {
    String? reason;
    if (next == 3) {
      reason = await showDialog<String>(
        context: context,
        builder: (_) => const _RejectBooking(),
      );
      if (!mounted || reason == null) return;
    } else if (!await confirm(
      '$label rezervaciju?',
      'Status rezervacije će se ažurirati.',
    )) {
      return;
    }
    if (!mounted) return;
    await run(() async {
      await widget.api.send('PUT', '$_consultations/bookings/$id/status', {
        'status': next,
        'reason': reason,
      });
      await load(page);
    });
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(widget.trainer ? 'Feel Good · Trener' : 'Konsultacije'),
      actions: [
        if (widget.onLogout != null) ...[
          _NoticesButton(api: widget.api),
          IconButton(
            tooltip: 'Promijeni lozinku',
            icon: const Icon(Icons.lock_outline),
            onPressed: () => Navigator.of(context).push(
              MaterialPageRoute<void>(
                builder: (_) => _ChangePasswordPage(api: widget.api),
              ),
            ),
          ),
          TextButton(onPressed: widget.onLogout, child: const Text('Odjava')),
        ],
      ],
    ),
    body: Padding(
      padding: const EdgeInsets.all(20),
      child: Column(
        children: [
          Wrap(
            spacing: 10,
            runSpacing: 8,
            children: [
              ChoiceChip(
                label: const Text('Slobodni termini'),
                selected: !bookings,
                onSelected: busy ? null : (_) => switchView(false),
              ),
              ChoiceChip(
                label: Text(staff ? 'Rezervacije' : 'Moje rezervacije'),
                selected: bookings,
                onSelected: busy ? null : (_) => switchView(true),
              ),
              if (staff)
                FilledButton.icon(
                  onPressed: busy ? null : createSlot,
                  icon: const Icon(Icons.add),
                  label: const Text('Dodaj termin'),
                ),
            ],
          ),
          const SizedBox(height: 14),
          TextField(
            controller: search,
            maxLength: 120,
            decoration: _searchBox(
              bookings && staff ? 'Trener ili član' : 'Pretraži po treneru',
              onSearch: busy ? null : () => run(() => load(1)),
            ),
            onSubmitted: (_) => run(() => load(1)),
          ),
          const SizedBox(height: 10),
          if (bookings && staff)
            Wrap(
              spacing: 12,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                DropdownButton<int>(
                  value: status ?? 0,
                  onChanged: busy
                      ? null
                      : (value) => run(() async {
                          status = value == 0 ? null : value;
                          await load(1);
                        }),
                  items: [
                    const DropdownMenuItem(
                      value: 0,
                      child: Text('Svi statusi'),
                    ),
                    for (
                      var index = 0;
                      index < _bookingStatuses.length;
                      index++
                    )
                      DropdownMenuItem(
                        value: index + 1,
                        child: Text(_bookingStatuses[index]),
                      ),
                  ],
                ),
                TextButton.icon(
                  icon: const Icon(Icons.calendar_today),
                  label: Text(day == null ? 'Datum termina' : _showDay(day!)),
                  onPressed: busy
                      ? null
                      : () async {
                          final selected = await showDatePicker(
                            context: context,
                            firstDate: DateTime(2020),
                            lastDate: DateTime(2100),
                            initialDate: day ?? DateTime.now(),
                          );
                          if (selected != null && mounted)
                            await run(() async {
                              day = selected;
                              await load(1);
                            });
                        },
                ),
                if (day != null)
                  TextButton(
                    onPressed: busy
                        ? null
                        : () => run(() async {
                            day = null;
                            await load(1);
                          }),
                    child: const Text('Ukloni datum'),
                  ),
              ],
            ),
          if (busy) const LinearProgressIndicator(),
          if (error case final message?)
            Text(
              message,
              style: TextStyle(color: Theme.of(context).colorScheme.error),
            ),
          Expanded(
            child: ListView(
              children: [
                if (items.isEmpty && !busy)
                  const ListTile(title: Text('Nema rezultata.')),
                for (final item in items)
                  if (bookings)
                    bookingCard(item)
                  else
                    Card(
                      child: ListTile(
                        title: Text(item['trainer'] as String),
                        subtitle: Text(_slotTime(item['startsAt'] as String)),
                        trailing: staff
                            ? item['editable'] != true
                                  ? null
                                  : Wrap(
                                      children: [
                                        TextButton(
                                          onPressed: busy
                                              ? null
                                              : () => moveSlot(item),
                                          child: const Text('Uredi'),
                                        ),
                                        TextButton(
                                          onPressed: busy
                                              ? null
                                              : () => deleteSlot(item),
                                          child: const Text('Obriši'),
                                        ),
                                      ],
                                    )
                            : TextButton(
                                onPressed: busy ? null : () => book(item),
                                child: const Text('Rezerviši'),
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
              Text('Stranica $page · $total'),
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

  Widget bookingCard(Json item) {
    final slot = item['slot'] as Json;
    final current = item['status'] as int;
    final id = item['id'] as int;
    final started = !DateTime.parse(
      slot['startsAt'] as String,
    ).isAfter(DateTime.now());
    final ended = !DateTime.parse(
      slot['endsAt'] as String,
    ).isAfter(DateTime.now());
    Widget action(int next, String label) => TextButton(
      onPressed: busy ? null : () => transition(id, next, label),
      child: Text(label),
    );
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    staff
                        ? "${item['member']} · ${slot['trainer']}"
                        : slot['trainer'] as String,
                    style: const TextStyle(fontWeight: FontWeight.bold),
                  ),
                ),
                const SizedBox(width: 8),
                _StatusBadge.booking(current),
              ],
            ),
            Text(
              _slotTime(slot['startsAt'] as String),
              style: const TextStyle(color: _muted),
            ),
            if (item['reason'] case final String reason) Text(reason),
            Wrap(
              children: [
                if (!widget.admin)
                  TextButton(
                    onPressed: busy
                        ? null
                        : () async {
                            await Navigator.of(context).push(
                              MaterialPageRoute<void>(
                                builder: (_) => _MessagesPage(
                                  api: widget.api,
                                  bookingId: id,
                                  closed: current == 3 || current == 4,
                                  title:
                                      (widget.trainer
                                              ? item['member']
                                              : slot['trainer'])
                                          as String,
                                ),
                              ),
                            );
                            if (mounted && widget.api.token == null)
                              setState(() => error = 'Sesija je istekla.');
                          },
                    child: const Text('Poruke'),
                  ),
                if (staff && current == 1 && !started) action(2, 'Potvrdi'),
                if (staff && current == 1) action(3, 'Odbij'),
                if ((current == 1 || current == 2) && (staff || !started))
                  action(4, 'Otkaži'),
                if (staff && current == 2 && ended) action(5, 'Završi'),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class _SlotForm extends StatefulWidget {
  const _SlotForm({required this.trainers, this.slot});
  final List<Json> trainers;

  /// The slot to move, or null for a new one.
  final Json? slot;

  @override
  State<_SlotForm> createState() => _SlotFormState();
}

class _SlotFormState extends State<_SlotForm> {
  late final slot = widget.slot;
  late final current = slot == null
      ? null
      : DateTime.parse(slot!['startsAt'] as String).toLocal();
  late String? trainer = slot == null
      ? widget.trainers.first['id'] as String
      : null;
  late DateTime? date = current;
  late TimeOfDay? start = current == null
      ? null
      : TimeOfDay.fromDateTime(current!);
  late int minutes = current == null
      ? 30
      : DateTime.parse(
          slot!['endsAt'] as String,
        ).difference(current!).inMinutes;
  String? error;

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(slot == null ? 'Dodaj termin' : 'Promijeni termin'),
    content: Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (slot != null)
          Text(slot!['trainer'] as String)
        else
          DropdownButton<String>(
            value: trainer,
            onChanged: (value) => setState(() => trainer = value!),
            items: [
              for (final entry in widget.trainers)
                DropdownMenuItem(
                  value: entry['id'] as String,
                  child: Text(entry['name'] as String),
                ),
            ],
          ),
        TextButton.icon(
          icon: const Icon(Icons.calendar_today),
          label: Text(date == null ? 'Datum' : _showDay(date!)),
          onPressed: () async {
            final now = DateTime.now();
            final value = await showDatePicker(
              context: context,
              initialDate: date ?? now,
              firstDate: now,
              lastDate: now.add(const Duration(days: 365)),
            );
            if (mounted && value != null) setState(() => date = value);
          },
        ),
        TextButton.icon(
          icon: const Icon(Icons.schedule),
          label: Text(start?.format(context) ?? 'Vrijeme početka'),
          onPressed: () async {
            final value = await showTimePicker(
              context: context,
              initialTime: start ?? TimeOfDay.now(),
            );
            if (mounted && value != null) setState(() => start = value);
          },
        ),
        DropdownButton<int>(
          value: minutes,
          onChanged: (value) => setState(() => minutes = value!),
          items: [
            for (final duration in {15, 30, 45, 60, 90, 120, minutes})
              DropdownMenuItem(value: duration, child: Text('$duration min')),
          ],
        ),
        if (error case final message?) Text(message),
      ],
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Odustani'),
      ),
      FilledButton(
        onPressed: () {
          final chosen = date;
          final time = start;
          if (chosen == null || time == null) {
            setState(() => error = 'Odaberite datum i vrijeme.');
            return;
          }
          final at = DateTime(
            chosen.year,
            chosen.month,
            chosen.day,
            time.hour,
            time.minute,
          );
          Navigator.pop(context, {
            'trainerId': ?trainer,
            'startsAt': at.toUtc().toIso8601String(),
            'endsAt': at
                .add(Duration(minutes: minutes))
                .toUtc()
                .toIso8601String(),
          });
        },
        child: const Text('Sačuvaj'),
      ),
    ],
  );
}

class _RejectBooking extends StatefulWidget {
  const _RejectBooking();

  @override
  State<_RejectBooking> createState() => _RejectBookingState();
}

class _RejectBookingState extends State<_RejectBooking> {
  final form = GlobalKey<FormState>();
  final text = TextEditingController();

  @override
  void dispose() {
    text.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Odbij rezervaciju'),
    content: Form(
      key: form,
      child: TextFormField(
        controller: text,
        maxLength: 500,
        maxLines: 3,
        decoration: const InputDecoration(labelText: 'Razlog odbijanja'),
        validator: (value) => value!.trim().isEmpty ? 'Unesite razlog.' : null,
      ),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Odustani'),
      ),
      FilledButton(
        onPressed: () {
          if (form.currentState!.validate())
            Navigator.pop(context, text.text.trim());
        },
        child: const Text('Odbij'),
      ),
    ],
  );
}
