part of 'feel_good_client.dart';

enum _Report { accounts, workouts, nutrition, consultations, transactions }

extension on _Report {
  String get title => switch (this) {
    _Report.accounts => 'Korisnici',
    _Report.workouts => 'Treninzi',
    _Report.nutrition => 'Planovi ishrane',
    _Report.consultations => 'Konsultacije',
    _Report.transactions => 'Transakcije',
  };

  String get route => switch (this) {
    _Report.accounts => '/api/admin/accounts',
    _Report.workouts => '/api/workouts',
    _Report.nutrition => '/api/nutrition-plans',
    _Report.consultations => '/api/consultations/bookings',
    _Report.transactions => '/api/payments',
  };

  List<String> get columns => switch (this) {
    _Report.accounts => ['Ime i prezime', 'Email', 'Uloga', 'Status'],
    _Report.workouts => ['Naziv', 'Trajanje', 'Status'],
    _Report.nutrition => ['Naziv', 'Trajanje', 'Kalorije dnevno', 'Status'],
    _Report.consultations => ['Član', 'Trener', 'Termin', 'Status'],
    _Report.transactions => ['Datum', 'Član', 'Članarina', 'Iznos', 'Status'],
  };

  List<String> cells(Json row) {
    final published = row['published'] == true ? 'Objavljeno' : 'Nacrt';
    final slot = row['slot'] as Json?;
    return switch (this) {
      _Report.accounts => [
        "${row['firstName']} ${row['lastName']}",
        "${row['email']}",
        _roles[row['role']] ?? '',
        row['active'] == true ? 'Aktivan' : 'Neaktivan',
      ],
      _Report.workouts => [
        "${row['name']}",
        "${row['durationMinutes']} min",
        published,
      ],
      _Report.nutrition => [
        "${row['name']}",
        "${row['durationDays']} dana",
        "${row['dailyCalories']} kcal",
        published,
      ],
      _Report.consultations => [
        "${row['member']}",
        "${slot!['trainer']}",
        _slotTime(slot['startsAt'] as String),
        _bookingStatuses[(row['status'] as int) - 1],
      ],
      _Report.transactions => [
        _localDay(row['createdAt']),
        "${row['memberName']}",
        "${row['planName']}",
        _price(row['amount']),
        [
          _option(_paymentStates, row['status'])!,
          ?_refundState(row),
        ].join('\n'),
      ],
    };
  }
}

String? _refundState(Json payment) =>
    switch ((payment['refund'] as Json?)?['status']) {
      1 => 'Povrat na čekanju',
      3 => 'Povrat odbijen',
      2 when payment['status'] != 4 => 'Povrat u obradi',
      _ => null,
    };

class _ReportsPage extends StatefulWidget {
  const _ReportsPage({required this.api});
  final Api api;

  @override
  State<_ReportsPage> createState() => _ReportsPageState();
}

class _ReportsPageState extends State<_ReportsPage> {
  final search = TextEditingController();
  _Report report = _Report.accounts;
  bool busy = false;
  DateTimeRange? period;
  String? error;

  @override
  void dispose() {
    search.dispose();
    super.dispose();
  }

  Future<void> export({required bool print}) async {
    if (busy) return;
    final selected = report;
    final term = search.text.trim();
    final range = selected == _Report.transactions ? period : null;
    final days = range == null
        ? ''
        : '&from=${_dayStart(range.start, 0)}&to=${_dayStart(range.end, 1)}';
    num income = 0;
    num returned = 0;
    setState(() {
      busy = true;
      error = null;
    });
    try {
      final rows = <List<String>>[];
      var page = 1;
      int total;
      const limit = 1000;
      do {
        final data = await widget.api.send(
          'GET',
          '${selected.route}?size=100&page=$page&search=${Uri.encodeQueryComponent(term)}$days',
        );
        total = data['total'] as int;
        if (total > limit)
          throw const ApiException(
            'Izvještaj može imati najviše 1000 redova. Suzi pretragu.',
          );
        final items = (data['items'] as List).cast<Json>();
        rows.addAll(items.map(selected.cells));
        if (selected == _Report.transactions)
          for (final item in items) {
            if (item['status'] == 2) income += item['amount'] as num;
            if (item['status'] == 4) returned += item['amount'] as num;
          }
        if (items.isEmpty) break;
        page++;
      } while (rows.length < total && page <= 10);

      final regular = pw.Font.ttf(
        await rootBundle.load(
          'packages/feel_good_client/assets/Lato-Regular.ttf',
        ),
      );
      final pdf = pw.Document();
      pdf.addPage(
        pw.MultiPage(
          pageFormat: PdfPageFormat.a4,
          theme: pw.ThemeData.withFont(base: regular, bold: regular),
          maxPages: 70,
          header: (_) => pw.Padding(
            padding: const pw.EdgeInsets.only(bottom: 16),
            child: pw.Text(
              'Feel Good  /  ${selected.title}',
              style: pw.TextStyle(
                fontSize: 20,
                color: PdfColor.fromHex('#8724e8'),
              ),
            ),
          ),
          footer: (context) => pw.Align(
            alignment: pw.Alignment.centerRight,
            child: pw.Text(
              'Stranica ${context.pageNumber}',
              style: const pw.TextStyle(fontSize: 9),
            ),
          ),
          build: (_) => [
            pw.Text(
              '${_showDay(DateTime.now())} · ${rows.length} zapisa${term.isEmpty ? '' : ' · Pretraga: $term'}${range == null ? '' : ' · Period: ${_showDay(range.start)} – ${_showDay(range.end)}'}',
              style: const pw.TextStyle(fontSize: 10),
            ),
            if (selected == _Report.transactions) ...[
              pw.SizedBox(height: 6),
              pw.Text(
                'Prihod: ${_price(income)} · Vraćeno: ${_price(returned)}',
                style: const pw.TextStyle(fontSize: 12),
              ),
            ],
            pw.SizedBox(height: 10),
            if (rows.isEmpty)
              pw.Text('Nema podataka za odabrani izvještaj.')
            else
              pw.TableHelper.fromTextArray(
                headers: selected.columns,
                data: rows,
                headerDecoration: pw.BoxDecoration(
                  color: PdfColor.fromHex('#f1e6fc'),
                ),
                headerStyle: const pw.TextStyle(fontSize: 10),
                cellStyle: const pw.TextStyle(fontSize: 9),
                cellPadding: const pw.EdgeInsets.all(7),
              ),
          ],
        ),
      );
      final name = 'feel-good-${selected.name}-${_dateKey(DateTime.now())}.pdf';
      final bytes = await pdf.save();
      if (!mounted) return;
      if (print) {
        await Printing.layoutPdf(name: name, onLayout: (_) async => bytes);
      } else {
        await Printing.sharePdf(bytes: bytes, filename: name);
      }
    } catch (failure) {
      if (mounted) error = _problemText(failure);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Izvještaji i analitika')),
    body: Center(
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: 620),
        child: _outlinedFields(
          context,
          ListView(
            padding: const EdgeInsets.all(24),
            children: [
              DropdownButtonFormField<_Report>(
                initialValue: report,
                decoration: const InputDecoration(
                  labelText: 'Vrsta izvještaja',
                ),
                items: [
                  for (final option in _Report.values)
                    DropdownMenuItem(value: option, child: Text(option.title)),
                ],
                onChanged: busy
                    ? null
                    : (value) => setState(() => report = value!),
              ),
              const SizedBox(height: 14),
              TextField(
                controller: search,
                maxLength: 120,
                enabled: !busy,
                decoration: const InputDecoration(
                  labelText: 'Pretraga (opcionalno)',
                ),
              ),
              if (report == _Report.transactions)
                Align(
                  alignment: Alignment.centerLeft,
                  child: Wrap(
                    children: [
                      TextButton.icon(
                        icon: const Icon(Icons.date_range),
                        label: Text(
                          period == null
                              ? 'Sav period'
                              : '${_showDay(period!.start)} – ${_showDay(period!.end)}',
                        ),
                        onPressed: busy
                            ? null
                            : () async {
                                final selected = await showDateRangePicker(
                                  context: context,
                                  firstDate: DateTime(2020),
                                  lastDate: DateTime.now(),
                                  initialDateRange: period,
                                );
                                if (selected != null && mounted)
                                  setState(() => period = selected);
                              },
                      ),
                      if (period != null)
                        TextButton(
                          onPressed: busy
                              ? null
                              : () => setState(() => period = null),
                          child: const Text('Ukloni period'),
                        ),
                    ],
                  ),
                ),
              if (error case final message?)
                Text(
                  message,
                  style: TextStyle(color: Theme.of(context).colorScheme.error),
                ),
              if (busy) const LinearProgressIndicator(),
              Wrap(
                spacing: 12,
                runSpacing: 8,
                children: [
                  FilledButton.icon(
                    onPressed: busy ? null : () => export(print: false),
                    icon: const Icon(Icons.download),
                    label: const Text('Preuzmi PDF'),
                  ),
                  OutlinedButton.icon(
                    onPressed: busy ? null : () => export(print: true),
                    icon: const Icon(Icons.print_outlined),
                    label: const Text('Ispiši'),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    ),
  );
}
