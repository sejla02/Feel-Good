part of 'feel_good_client.dart';

class _AccountPage extends StatefulWidget {
  const _AccountPage({required this.api, this.registration = false});

  final Api api;
  final bool registration;

  @override
  State<_AccountPage> createState() => _AccountPageState();
}

class _AccountPageState extends State<_AccountPage> {
  final form = GlobalKey<FormState>();
  final username = TextEditingController();
  final email = TextEditingController();
  final first = TextEditingController();
  final last = TextEditingController();
  final password = TextEditingController();
  DateTime? birth;
  bool busy = false;
  bool loaded = false;
  String? error;

  @override
  void initState() {
    super.initState();
    loaded = widget.registration;
    if (!loaded)
      run(() async {
        final profile = await widget.api.send('GET', '/api/me/profile');
        if (!mounted) return;
        first.text = profile['firstName'] as String;
        last.text = profile['lastName'] as String;
        email.text = profile['email'] as String;
        username.text = profile['username'] as String;
        birth = DateTime.tryParse(profile['birthDate'] as String? ?? '');
        loaded = true;
      });
  }

  Future<void> run(Future<void> Function() action) async {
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

  Future<void> save() async {
    if (!form.currentState!.validate()) return;
    if (widget.registration && birth == null) {
      setState(() => error = 'Odaberite datum rođenja.');
      return;
    }
    await run(() async {
      final data = {
        'firstName': first.text.trim(),
        'lastName': last.text.trim(),
        'birthDate': birth == null ? null : _dateKey(birth!),
      };
      if (widget.registration) {
        await widget.api.send('POST', '/api/auth/register', {
          ...data,
          'email': email.text.trim(),
          'username': username.text.trim(),
          'password': password.text,
        });
      } else {
        await widget.api.send('PUT', '/api/me/profile', data);
      }
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            widget.registration
                ? 'Račun je kreiran. Možete se prijaviti.'
                : 'Profil je sačuvan.',
          ),
        ),
      );
      Navigator.pop(context);
    });
  }

  Widget field(
    TextEditingController controller,
    String label,
    int limit, {
    bool readOnly = false,
    bool obscure = false,
    String? Function(String)? check,
  }) => TextFormField(
    controller: controller,
    readOnly: readOnly,
    obscureText: obscure,
    maxLength: readOnly ? null : limit,
    decoration: InputDecoration(labelText: label),
    validator: readOnly
        ? null
        : (text) {
            final value = text ?? '';
            if (value.trim().isEmpty) return 'Unesite ${label.toLowerCase()}.';
            return check?.call(value);
          },
  );

  @override
  void dispose() {
    for (final controller in [username, email, first, last, password]) {
      controller.dispose();
    }
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(widget.registration ? 'Registracija' : 'Moj profil'),
    ),
    body: Center(
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: 520),
        child: Form(
          key: form,
          child: ListView(
            padding: const EdgeInsets.all(20),
            children: [
              if (busy) const LinearProgressIndicator(),
              if (error case final message?)
                Text(
                  message,
                  style: TextStyle(color: Theme.of(context).colorScheme.error),
                ),
              if (loaded) ...[
                field(
                  username,
                  'Korisničko ime',
                  32,
                  readOnly: !widget.registration,
                  check: (text) =>
                      RegExp(r'^[a-zA-Z0-9_.-]{3,32}$').hasMatch(text.trim())
                      ? null
                      : 'Unesite 3–32 slova, broja ili znakova . _ -',
                ),
                field(
                  email,
                  'Email',
                  254,
                  readOnly: !widget.registration,
                  check: (text) =>
                      RegExp(
                        r'^[^\s@]+@[^\s@]+\.[^\s@]+$',
                      ).hasMatch(text.trim())
                      ? null
                      : 'Unesite valjanu email adresu.',
                ),
                field(first, 'Ime', 80),
                field(last, 'Prezime', 80),
                if (widget.registration)
                  field(
                    password,
                    'Lozinka',
                    128,
                    obscure: true,
                    check: (text) => text.length >= 12
                        ? null
                        : 'Unesite najmanje 12 znakova.',
                  ),
                TextButton.icon(
                  icon: const Icon(Icons.calendar_today),
                  label: Text(
                    birth == null ? 'Datum rođenja' : _dateKey(birth!),
                  ),
                  onPressed: busy
                      ? null
                      : () async {
                          final choice = await showDatePicker(
                            context: context,
                            initialDate: birth ?? DateTime(2000),
                            firstDate: DateTime(1900),
                            lastDate: DateTime.now(),
                          );
                          if (choice != null && mounted)
                            setState(() => birth = choice);
                        },
                ),
                FilledButton(
                  onPressed: busy ? null : save,
                  child: Text(widget.registration ? 'Registruj se' : 'Sačuvaj'),
                ),
              ],
            ],
          ),
        ),
      ),
    ),
  );
}

class _AdminAccounts extends StatefulWidget {
  const _AdminAccounts({required this.api});
  final Api api;

  @override
  State<_AdminAccounts> createState() => _AdminAccountsState();
}

class _AdminAccountsState extends State<_AdminAccounts> {
  final search = TextEditingController();
  List<Json> accounts = [];
  int page = 1;
  int total = 0;
  bool busy = false;
  String? error;

  @override
  void initState() {
    super.initState();
    run(() => load(1));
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

  Future<void> load(int number) async {
    final term = Uri.encodeQueryComponent(search.text.trim());
    final data = await widget.api.send(
      'GET',
      '/api/admin/accounts?search=$term&page=$number',
    );
    if (!mounted) return;
    accounts = (data['items'] as List).cast<Json>();
    total = data['total'] as int;
    page = number;
  }

  Future<void> toggle(Json account) async {
    final active = account['active'] == true;
    if (active) {
      final confirmed = await showDialog<bool>(
        context: context,
        builder: (context) => AlertDialog(
          title: const Text('Deaktivirati račun?'),
          content: const Text(
            'Prijavljene sesije ovog korisnika bit će odjavljene.',
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(context, false),
              child: const Text('Odustani'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(context, true),
              child: const Text('Deaktiviraj'),
            ),
          ],
        ),
      );
      if (!mounted || confirmed != true) return;
    }
    await run(() async {
      await widget.api.send(
        'PUT',
        "/api/admin/accounts/${account['id']}/active",
        {'active': !active},
      );
      await load(page);
    });
  }

  @override
  void dispose() {
    search.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Upravljanje korisnicima')),
    backgroundColor: const Color(0xfff5f6f8),
    body: Padding(
      padding: const EdgeInsets.all(24),
      child: Column(
        children: [
          TextField(
            controller: search,
            maxLength: 120,
            decoration: InputDecoration(
              labelText: 'Ime, korisničko ime ili email',
              suffixIcon: IconButton(
                tooltip: 'Pretraži',
                icon: const Icon(Icons.search),
                onPressed: busy ? null : () => run(() => load(1)),
              ),
            ),
            onSubmitted: (_) => run(() => load(1)),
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
                if (accounts.isEmpty && !busy)
                  const ListTile(title: Text('Nema korisnika za prikaz.')),
                for (final account in accounts)
                  Card(
                    child: ListTile(
                      title: Text(
                        "${account['firstName']} ${account['lastName']}",
                      ),
                      subtitle: Text(
                        "${account['email']} · ${account['role']} · ${account['active'] == true ? 'Aktivan' : 'Neaktivan'}",
                      ),
                      trailing: account['role'] == 'Admin'
                          ? null
                          : TextButton(
                              onPressed: busy ? null : () => toggle(account),
                              child: Text(
                                account['active'] == true
                                    ? 'Deaktiviraj'
                                    : 'Aktiviraj',
                              ),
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
              Text('Stranica $page · $total korisnika'),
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
