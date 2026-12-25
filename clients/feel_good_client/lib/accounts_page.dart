part of 'feel_good_client.dart';

const _sexes = ['Ženski', 'Muški'];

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
  final height = TextEditingController();
  final weight = TextEditingController();
  int? goal;
  int? sex;
  Uint8List? photo;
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
        goal = profile['goalId'] as int?;
        sex = profile['sex'] as int?;
        height.text = profile['heightCm']?.toString() ?? '';
        loaded = true;
        await loadPhoto();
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
      if (mounted) error = _problemText(failure);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> loadPhoto() async {
    final profilePhoto = await widget.api.photo();
    if (mounted) photo = profilePhoto;
  }

  Future<void> choosePhoto() => run(() async {
    final picture = await _pickPicture(512);
    if (picture == null) return;
    await widget.api.upload('/api/me/photo', picture);
    if (mounted) photo = picture;
  });

  Future<void> removePhoto() => run(() async {
    await widget.api.send('DELETE', '/api/me/photo');
    if (mounted) photo = null;
  });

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
        'goalId': goal,
        'sex': sex,
        'heightCm': _decimal(height.text),
      };
      if (widget.registration) {
        await widget.api.send('POST', '/api/auth/register', {
          ...data,
          'email': email.text.trim(),
          'username': username.text.trim(),
          'password': password.text,
          'weightKg': _decimal(weight.text),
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
  }) => _spaced(
    TextFormField(
      controller: controller,
      readOnly: readOnly,
      obscureText: obscure,
      maxLength: readOnly ? null : limit,
      decoration: InputDecoration(labelText: label),
      validator: readOnly
          ? null
          : (text) {
              final value = text ?? '';
              if (value.trim().isEmpty)
                return 'Unesite ${label.toLowerCase()}.';
              return check?.call(value);
            },
    ),
  );

  Widget measure(
    TextEditingController controller,
    String label,
    int min,
    int max,
  ) => _spaced(
    TextFormField(
      controller: controller,
      decoration: InputDecoration(labelText: label),
      keyboardType: const TextInputType.numberWithOptions(decimal: true),
      validator: (text) {
        if ((text ?? '').trim().isEmpty) {
          return controller == height && weight.text.trim().isNotEmpty
              ? 'Unesite visinu uz težinu.'
              : null;
        }
        return _checkDecimal(text, min, max);
      },
    ),
  );

  Widget _spaced(Widget child) =>
      Padding(padding: const EdgeInsets.only(top: 12), child: child);

  @override
  void dispose() {
    for (final controller in [
      username,
      email,
      first,
      last,
      password,
      height,
      weight,
    ]) {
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
        child: _outlinedFields(
          context,
          Form(
            key: form,
            child: ListView(
              padding: const EdgeInsets.all(20),
              children: [
                if (busy) const LinearProgressIndicator(),
                if (error case final message?)
                  Text(
                    message,
                    style: TextStyle(
                      color: Theme.of(context).colorScheme.error,
                    ),
                  ),
                if (loaded) ...[
                  if (!widget.registration) ...[
                    Center(
                      child: CircleAvatar(
                        radius: 44,
                        foregroundImage: photo == null
                            ? null
                            : MemoryImage(photo!),
                        child: const Icon(Icons.person_outline, size: 40),
                      ),
                    ),
                    Wrap(
                      alignment: WrapAlignment.center,
                      children: [
                        TextButton.icon(
                          icon: const Icon(Icons.photo_outlined),
                          label: const Text('Odaberi sliku'),
                          onPressed: busy ? null : choosePhoto,
                        ),
                        if (photo != null)
                          TextButton.icon(
                            icon: const Icon(Icons.delete_outline),
                            label: const Text('Ukloni sliku'),
                            onPressed: busy ? null : removePhoto,
                          ),
                      ],
                    ),
                  ],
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
                      birth == null ? 'Datum rođenja' : _showDay(birth!),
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
                  _spaced(
                    _referenceChoice(
                      widget.api,
                      widget.registration
                          ? '/api/auth/register/goals'
                          : _goalsPath,
                      'Cilj',
                      goal,
                      busy ? null : (value) => goal = value,
                    ),
                  ),
                  _spaced(
                    _choice(
                      'Spol',
                      _sexes,
                      sex,
                      busy ? null : (value) => sex = value,
                    ),
                  ),
                  measure(height, 'Visina (cm)', 50, 250),
                  if (widget.registration)
                    measure(weight, 'Težina (kg)', 10, 500),
                  const SizedBox(height: 16),
                  FilledButton(
                    onPressed: busy ? null : save,
                    child: Text(
                      widget.registration ? 'Registruj se' : 'Sačuvaj',
                    ),
                  ),
                  if (!widget.registration)
                    TextButton.icon(
                      icon: const Icon(Icons.lock_outline),
                      label: const Text('Promijeni lozinku'),
                      onPressed: busy
                          ? null
                          : () => Navigator.of(context).push(
                              MaterialPageRoute<void>(
                                builder: (_) =>
                                    _ChangePasswordPage(api: widget.api),
                              ),
                            ),
                    ),
                ],
              ],
            ),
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
      if (mounted) error = _problemText(failure);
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

  Future<void> edit([Json? account]) => run(() async {
    final data = await showDialog<Json>(
      context: context,
      builder: (_) => _AccountForm(api: widget.api, account: account),
    );
    if (data == null) return;
    await widget.api.send(
      account == null ? 'POST' : 'PUT',
      '/api/admin/accounts${account == null ? '' : '/${account['id']}'}',
      data,
    );
    await load(account == null ? 1 : page);
  });

  Future<void> remove(Json account) => run(() async {
    final confirmed = await _confirm(
      context,
      'Trajno obrisati račun?',
      '${account['firstName']} ${account['lastName']}: lični podaci, napredak, dnevnik treninga i obavijesti se trajno brišu, a buduće konsultacije otkazuju. '
          'Aktivna Premium članarina prestaje bez povrata novca. Uplate, poruke i ocjene ostaju bez imena korisnika. Ovo se ne može vratiti.',
      'Obriši',
    );
    if (!confirmed) return;
    await widget.api.send('DELETE', '/api/admin/accounts/${account['id']}');
    await load(accounts.length == 1 && page > 1 ? page - 1 : page);
  });

  Future<void> history(Json account) async {
    await Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (_) => _AccountHistoryPage(api: widget.api, account: account),
      ),
    );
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
    appBar: AppBar(
      title: const Text('Upravljanje korisnicima'),
      actions: [
        Padding(
          padding: const EdgeInsets.only(right: 24),
          child: FilledButton.icon(
            onPressed: busy ? null : edit,
            icon: const Icon(Icons.add),
            label: const Text('Novi korisnik'),
          ),
        ),
      ],
    ),
    body: Padding(
      padding: const EdgeInsets.all(24),
      child: Column(
        children: [
          TextField(
            controller: search,
            maxLength: 120,
            decoration: _searchBox(
              'Ime, korisničko ime ili email',
              onSearch: busy ? null : () => run(() => load(1)),
            ),
            onSubmitted: (_) => run(() => load(1)),
          ),
          const SizedBox(height: 10),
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
                      title: Row(
                        children: [
                          Flexible(
                            child: Text(
                              "${account['firstName']} ${account['lastName']}",
                            ),
                          ),
                          const SizedBox(width: 10),
                          account['active'] == true
                              ? const _StatusBadge('Aktivan', _Tone.good)
                              : const _StatusBadge('Neaktivan', _Tone.neutral),
                        ],
                      ),
                      subtitle: Text(
                        "${account['email']} · ${_roles[account['role']]}${account['specialty'] == null ? '' : ' (${account['specialty']})'}",
                      ),
                      trailing: Wrap(
                        children: [
                          TextButton(
                            onPressed: busy ? null : () => history(account),
                            child: const Text('Historija'),
                          ),
                          if (account['role'] != 'Admin') ...[
                            TextButton(
                              onPressed: busy ? null : () => edit(account),
                              child: const Text('Uredi'),
                            ),
                            TextButton(
                              onPressed: busy ? null : () => toggle(account),
                              child: Text(
                                account['active'] == true
                                    ? 'Deaktiviraj'
                                    : 'Aktiviraj',
                              ),
                            ),
                            TextButton(
                              onPressed: busy ? null : () => remove(account),
                              child: const Text('Obriši'),
                            ),
                          ],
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
