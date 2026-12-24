part of 'feel_good_client.dart';

enum _Report { accounts, workouts, nutrition, consultations }

extension on _Report {
  String get title => switch (this) {
    _Report.accounts => 'Korisnici',
    _Report.workouts => 'Treninzi',
    _Report.nutrition => 'Planovi ishrane',
    _Report.consultations => 'Konsultacije',
  };

  String get route => switch (this) {
    _Report.accounts => '/api/admin/accounts',
    _Report.workouts => '/api/workouts',
    _Report.nutrition => '/api/nutrition-plans',
    _Report.consultations => '/api/consultations/bookings',
  };

  List<String> get columns => switch (this) {
    _Report.accounts => ['Ime i prezime', 'Email', 'Uloga', 'Status'],
    _Report.workouts => ['Naziv', 'Trajanje', 'Status'],
    _Report.nutrition => ['Naziv', 'Trajanje', 'Kalorije dnevno', 'Status'],
    _Report.consultations => ['Član', 'Trener', 'Termin', 'Status'],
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
    };
  }
}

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
          '${selected.route}?size=100&page=$page&search=${Uri.encodeQueryComponent(term)}',
        );
        total = data['total'] as int;
        if (total > limit)
          throw const ApiException(
            'Izvještaj može imati najviše 1000 redova. Suzi pretragu.',
          );
        final items = (data['items'] as List).cast<Json>();
        rows.addAll(items.map(selected.cells));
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
              '${_dateKey(DateTime.now())} · ${rows.length} zapisa${term.isEmpty ? '' : ' · Pretraga: $term'}',
              style: const pw.TextStyle(fontSize: 10),
            ),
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
      if (mounted) error = failure.toString();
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
        child: ListView(
          padding: const EdgeInsets.all(24),
          children: [
            DropdownButtonFormField<_Report>(
              initialValue: report,
              decoration: const InputDecoration(labelText: 'Vrsta izvještaja'),
              items: [
                for (final option in _Report.values)
                  DropdownMenuItem(value: option, child: Text(option.title)),
              ],
              onChanged: busy
                  ? null
                  : (value) => setState(() => report = value!),
            ),
            TextField(
              controller: search,
              maxLength: 120,
              enabled: !busy,
              decoration: const InputDecoration(
                labelText: 'Pretraga (opcionalno)',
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
  );
}
