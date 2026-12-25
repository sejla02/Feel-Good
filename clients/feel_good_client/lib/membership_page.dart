part of 'feel_good_client.dart';

const _paymentStates = ['Čeka uplatu', 'Plaćeno', 'Isteklo', 'Vraćen novac'];

String _price(Object? amount) =>
    '${(amount as num).toStringAsFixed(2).replaceFirst('.', ',')} KM';

String? _refundText(Json payment) {
  final refund = payment['refund'] as Json?;
  if (refund == null) return null;
  return switch (refund['status']) {
    1 => 'Zahtjev za povrat čeka odgovor: ${refund['reason']}',
    3 => 'Povrat je odbijen: ${refund['note']}',
    _ when refund['unfinished'] == true => 'Povrat čeka potvrdu servisa.',
    _ => 'Povrat je odobren.',
  };
}

Widget _paymentNote(Json payment, String text) => Column(
  crossAxisAlignment: CrossAxisAlignment.start,
  children: [
    Text(text),
    const SizedBox(height: 4),
    _StatusBadge.payment(payment['status'] as int),
    if (_refundText(payment) case final note?) Text(note),
  ],
);

/// Asks for a text. Returns null when the dialog is closed.
Future<String?> _askText(
  BuildContext context,
  String title,
  String label,
  String action,
) => showDialog<String>(
  context: context,
  builder: (_) => _TextDialog(title: title, label: label, action: action),
);

class _TextDialog extends StatefulWidget {
  const _TextDialog({
    required this.title,
    required this.label,
    required this.action,
  });

  final String title, label, action;

  @override
  State<_TextDialog> createState() => _TextDialogState();
}

class _TextDialogState extends State<_TextDialog> {
  final form = GlobalKey<FormState>();
  final text = TextEditingController();

  @override
  void dispose() {
    text.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(widget.title),
    content: Form(
      key: form,
      child: TextFormField(
        controller: text,
        maxLength: 500,
        minLines: 1,
        maxLines: 4,
        decoration: InputDecoration(labelText: widget.label),
        validator: (value) =>
            value!.trim().isEmpty ? 'Ovo polje je obavezno.' : null,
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
        child: Text(widget.action),
      ),
    ],
  );
}

class _MembershipPage extends StatefulWidget {
  const _MembershipPage({required this.api, this.returned = false});

  final Api api;

  /// The member has just come back from the payment page.
  final bool returned;

  @override
  State<_MembershipPage> createState() => _MembershipPageState();
}

class _MembershipPageState extends State<_MembershipPage> {
  /// How many of these pages are open.
  static int open = 0;

  Json? membership;
  List<Json> plans = [];
  List<Json> payments = [];
  int page = 1;
  int total = 0;
  int? waiting;
  bool busy = false;
  String? error;
  late final AppLifecycleListener lifecycle;

  @override
  void initState() {
    super.initState();
    open++;
    // The payment is made in the browser, so look for its result on return.
    lifecycle = AppLifecycleListener(
      onResume: () {
        if (waiting case final id?) _run(() => _check(id));
      },
    );
    _run(() async {
      await _load(1);
      final latest = payments.firstOrNull;
      if (!widget.returned || latest == null) return;
      if (latest['status'] == 1) waiting = latest['id'] as int;
      await _check(latest['id'] as int);
    });
  }

  @override
  void dispose() {
    open--;
    lifecycle.dispose();
    super.dispose();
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
    final (current, offer, history) = await (
      widget.api.send('GET', '/api/me/membership'),
      widget.api.all('/api/membership-plans'),
      widget.api.send('GET', '/api/me/payments?page=$nextPage'),
    ).wait;
    if (!mounted) return;
    membership = current;
    plans = offer;
    payments = (history['items'] as List).cast<Json>();
    total = history['total'] as int;
    page = nextPage;
  }

  Future<void> _buy(Json plan) => _run(() async {
    final checkout = await widget.api.send('POST', '/api/me/payments', {
      'planId': plan['id'],
    });
    waiting = checkout['id'] as int;
    await _load(1);
    final opened = await launchUrl(
      Uri.parse(checkout['url'] as String),
      mode: LaunchMode.externalApplication,
    );
    if (!opened)
      throw const ApiException('Stranicu za plaćanje nije moguće otvoriti.');
  });

  Future<void> _check(int id) async {
    final result = await widget.api.send('POST', '/api/me/payments/$id/check');
    final status = result['status'] as int;
    if (status != 1) waiting = null;
    await _load(page);
    if (!mounted) return;
    final message = switch (status) {
      1 => 'Uplata još nije potvrđena.',
      2 => 'Uplata je uspješna. Premium članarina je aktivna.',
      3 => 'Ovo plaćanje je isteklo. Ništa nije naplaćeno.',
      _ => 'Novac za ovu uplatu je vraćen.',
    };
    ScaffoldMessenger.of(
      context,
    ).showSnackBar(SnackBar(content: Text(message)));
  }

  Future<void> _refund(int id) => _run(() async {
    final reason = await _askText(
      context,
      'Zatražiti povrat novca?',
      'Razlog',
      'Pošalji zahtjev',
    );
    if (reason == null) return;
    await widget.api.send('POST', '/api/me/payments/$id/refund', {
      'reason': reason,
    });
    await _load(page);
  });

  @override
  Widget build(BuildContext context) {
    final titles = Theme.of(context).textTheme;
    final premium = membership?['premium'] == true;
    final enabled = membership?['paymentsEnabled'] == true;
    return Scaffold(
      appBar: AppBar(title: const Text('Članarina')),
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
          else if (membership != null) ...[
            Card(
              child: ListTile(
                leading: Icon(
                  premium ? Icons.workspace_premium : Icons.lock_outline,
                ),
                title: Text(
                  premium ? 'Premium je aktivan' : 'Nemate Premium članarinu',
                ),
                subtitle: Text(
                  premium
                      ? 'Vrijedi do ${_localDay(membership!['until'])}'
                      : 'Premium otključava sve treninge i planove ishrane.',
                ),
              ),
            ),
            const SizedBox(height: 16),
            Text('Ponuda', style: titles.titleLarge),
            if (!enabled)
              const ListTile(title: Text('Plaćanje trenutno nije dostupno.')),
            if (plans.isEmpty)
              const ListTile(title: Text('Nema članarina u ponudi.')),
            for (final plan in plans)
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(plan['name'] as String, style: titles.titleMedium),
                      const SizedBox(height: 4),
                      Text(plan['description'] as String),
                      const SizedBox(height: 12),
                      Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          Text(
                            '${_price(plan['price'])} · ${plan['durationDays']} dana',
                          ),
                          FilledButton(
                            onPressed: busy || !enabled
                                ? null
                                : () => _buy(plan),
                            child: Text(premium ? 'Produži' : 'Kupi'),
                          ),
                        ],
                      ),
                    ],
                  ),
                ),
              ),
            const SizedBox(height: 16),
            Text('Moje uplate', style: titles.titleLarge),
            if (payments.isEmpty) const ListTile(title: Text('Nema uplata.')),
            for (final payment in payments)
              Card(
                child: ListTile(
                  title: Text(
                    '${payment['planName']} · ${_price(payment['amount'])}',
                  ),
                  subtitle: _paymentNote(
                    payment,
                    _localDay(payment['createdAt']),
                  ),
                  trailing: switch (payment['status']) {
                    1 => TextButton(
                      onPressed: busy
                          ? null
                          : () => _run(() => _check(payment['id'] as int)),
                      child: const Text('Provjeri'),
                    ),
                    2
                        when payment['refund'] == null ||
                            payment['refund']['status'] == 3 =>
                      TextButton(
                        onPressed: busy
                            ? null
                            : () => _refund(payment['id'] as int),
                        child: const Text('Povrat'),
                      ),
                    _ => null,
                  },
                ),
              ),
            if (total > 20)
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

class _AdminPayments extends StatefulWidget {
  const _AdminPayments({required this.api});

  final Api api;

  @override
  State<_AdminPayments> createState() => _AdminPaymentsState();
}

class _AdminPaymentsState extends State<_AdminPayments> {
  final search = TextEditingController();
  List<Json> plans = [];
  List<Json> payments = [];
  int status = 0;
  bool openRefund = false;
  int page = 1;
  int total = 0;
  bool busy = false;
  String? error;

  @override
  void initState() {
    super.initState();
    _run(() => _load(1));
  }

  @override
  void dispose() {
    search.dispose();
    super.dispose();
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
    final query = Uri(
      queryParameters: {
        'page': '$nextPage',
        'search': search.text.trim(),
        'openRefund': '$openRefund',
        if (status > 0) 'status': '$status',
      },
    ).query;
    final (offer, history) = await (
      widget.api.all('/api/membership-plans'),
      widget.api.send('GET', '/api/payments?$query'),
    ).wait;
    if (!mounted) return;
    plans = offer;
    payments = (history['items'] as List).cast<Json>();
    total = history['total'] as int;
    page = nextPage;
  }

  Future<void> _edit([Json? plan]) => _run(() async {
    final data = await showDialog<Json>(
      context: context,
      builder: (_) => _MembershipPlanForm(plan: plan),
    );
    if (data == null) return;
    await widget.api.send(
      plan == null ? 'POST' : 'PUT',
      '/api/membership-plans${plan == null ? '' : '/${plan['id']}'}',
      data,
    );
    await _load(page);
  });

  Future<void> _approve(Json payment) => _run(() async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Odobriti povrat novca?'),
        content: Text(
          '${payment['memberName']} dobija nazad ${_price(payment['amount'])}, a ova članarina prestaje vrijediti.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Odustani'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Odobri povrat'),
          ),
        ],
      ),
    );
    if (confirmed == true) await _decide(payment, {'approve': true});
  });

  Future<void> _reject(Json payment) => _run(() async {
    final note = await _askText(
      context,
      'Odbiti zahtjev za povrat?',
      'Razlog odbijanja',
      'Odbij',
    );
    if (note != null) await _decide(payment, {'approve': false, 'note': note});
  });

  Future<void> _decide(Json payment, Json decision) async {
    try {
      await widget.api.send(
        'PUT',
        '/api/payments/${payment['id']}/refund',
        decision,
      );
    } finally {
      if (widget.api.token != null) await _load(page);
    }
  }

  @override
  Widget build(BuildContext context) {
    final titles = Theme.of(context).textTheme;
    return Scaffold(
      appBar: AppBar(title: const Text('Članarine i uplate')),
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
            Row(
              children: [
                Expanded(child: Text('Ponuda', style: titles.titleLarge)),
                FilledButton.icon(
                  onPressed: busy ? null : _edit,
                  icon: const Icon(Icons.add),
                  label: const Text('Nova članarina'),
                ),
              ],
            ),
            for (final plan in plans)
              Card(
                child: ListTile(
                  title: Text(plan['name'] as String),
                  subtitle: Text(
                    '${_price(plan['price'])} · ${plan['durationDays']} dana · ${plan['active'] == true ? 'U ponudi' : 'Nije u ponudi'}',
                  ),
                  trailing: TextButton(
                    onPressed: busy ? null : () => _edit(plan),
                    child: const Text('Uredi'),
                  ),
                ),
              ),
            const SizedBox(height: 16),
            Text('Uplate', style: titles.titleLarge),
            const SizedBox(height: 8),
            Row(
              children: [
                Expanded(
                  child: TextField(
                    controller: search,
                    maxLength: 120,
                    decoration: _searchBox(
                      'Pretraži po članu',
                      onSearch: busy ? null : () => _run(() => _load(1)),
                    ),
                    onSubmitted: (_) => _run(() => _load(1)),
                  ),
                ),
              ],
            ),
            Wrap(
              spacing: 16,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                DropdownButton<int>(
                  value: status,
                  items: [
                    const DropdownMenuItem(value: 0, child: Text('Sve uplate')),
                    for (var index = 0; index < _paymentStates.length; index++)
                      DropdownMenuItem(
                        value: index + 1,
                        child: Text(_paymentStates[index]),
                      ),
                  ],
                  onChanged: busy
                      ? null
                      : (value) => _run(() async {
                          status = value!;
                          await _load(1);
                        }),
                ),
                FilterChip(
                  label: const Text('Zahtjevi za povrat'),
                  selected: openRefund,
                  onSelected: busy
                      ? null
                      : (value) => _run(() async {
                          openRefund = value;
                          await _load(1);
                        }),
                ),
              ],
            ),
            if (!busy && payments.isEmpty)
              const ListTile(title: Text('Nema uplata za prikaz.')),
            for (final payment in payments)
              Card(
                child: ListTile(
                  title: Text(
                    '${payment['memberName']} (${payment['username']}) · ${_price(payment['amount'])}',
                  ),
                  subtitle: _paymentNote(
                    payment,
                    '${payment['planName']} · ${_localDay(payment['createdAt'])}',
                  ),
                  trailing: _refundActions(payment),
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
                Text('Stranica $page · ukupno $total'),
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

  Widget? _refundActions(Json payment) {
    final refund = payment['refund'] as Json?;
    final unfinished = refund?['unfinished'] == true;
    if (refund == null || (refund['status'] != 1 && !unfinished)) return null;
    return Wrap(
      children: [
        TextButton(
          onPressed: busy ? null : () => _approve(payment),
          child: Text(unfinished ? 'Ponovi povrat' : 'Odobri povrat'),
        ),
        if (!unfinished)
          TextButton(
            onPressed: busy ? null : () => _reject(payment),
            child: const Text('Odbij'),
          ),
      ],
    );
  }
}

class _MembershipPlanForm extends StatefulWidget {
  const _MembershipPlanForm({this.plan});

  final Json? plan;

  @override
  State<_MembershipPlanForm> createState() => _MembershipPlanFormState();
}

class _MembershipPlanFormState extends State<_MembershipPlanForm> {
  final form = GlobalKey<FormState>();
  late final name = TextEditingController(text: widget.plan?['name']);
  late final description = TextEditingController(
    text: widget.plan?['description'],
  );
  late final price = TextEditingController(
    text: (widget.plan?['price'] as num?)?.toStringAsFixed(2),
  );
  late final days = TextEditingController(
    text: widget.plan?['durationDays']?.toString(),
  );
  late bool active = widget.plan?['active'] as bool? ?? true;

  @override
  void dispose() {
    for (final controller in [name, description, price, days]) {
      controller.dispose();
    }
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(widget.plan == null ? 'Nova članarina' : 'Uredi članarinu'),
    content: SizedBox(
      width: 420,
      child: SingleChildScrollView(
        child: Form(
          key: form,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              TextFormField(
                controller: name,
                maxLength: 120,
                decoration: const InputDecoration(labelText: 'Naziv'),
                validator: (text) =>
                    text!.trim().isEmpty ? 'Unesite naziv.' : null,
              ),
              TextFormField(
                controller: description,
                maxLength: 1000,
                minLines: 2,
                maxLines: 4,
                decoration: const InputDecoration(labelText: 'Opis'),
                validator: (text) =>
                    text!.trim().isEmpty ? 'Unesite opis.' : null,
              ),
              TextFormField(
                controller: price,
                keyboardType: const TextInputType.numberWithOptions(
                  decimal: true,
                ),
                decoration: const InputDecoration(labelText: 'Cijena (KM)'),
                validator: (text) => _checkDecimal(text, 1, 10000),
              ),
              TextFormField(
                controller: days,
                keyboardType: TextInputType.number,
                decoration: const InputDecoration(
                  labelText: 'Trajanje u danima',
                ),
                validator: (text) {
                  final value = int.tryParse(text!.trim());
                  return value == null || value < 1 || value > 365
                      ? 'Unesite 1–365.'
                      : null;
                },
              ),
              SwitchListTile(
                title: const Text('U ponudi'),
                value: active,
                onChanged: (value) => setState(() => active = value),
              ),
            ],
          ),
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
            'description': description.text.trim(),
            'price': _decimal(price.text),
            'durationDays': int.parse(days.text.trim()),
            'active': active,
          });
        },
        child: const Text('Sačuvaj'),
      ),
    ],
  );
}
