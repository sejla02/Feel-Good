part of 'feel_good_client.dart';

Widget _passwordField(
  TextEditingController controller,
  String label, {
  required String? Function(String) check,
}) => Padding(
  padding: const EdgeInsets.only(top: 12),
  child: TextFormField(
    controller: controller,
    obscureText: true,
    maxLength: 128,
    decoration: InputDecoration(labelText: label),
    validator: (text) => check(text ?? ''),
  ),
);

String? _checkNewPassword(String text) =>
    text.length >= 12 ? null : 'Unesite najmanje 12 znakova.';

Widget _passwordForm(
  String title,
  GlobalKey<FormState> form,
  List<Widget> children,
) => Scaffold(
  appBar: AppBar(title: Text(title)),
  body: Builder(
    builder: (context) => _outlinedFields(
      context,
      Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 520),
          child: Form(
            key: form,
            child: ListView(
              padding: const EdgeInsets.all(20),
              children: children,
            ),
          ),
        ),
      ),
    ),
  ),
);

class _ForgotPasswordPage extends StatefulWidget {
  const _ForgotPasswordPage({required this.api, required this.login});
  final Api api;
  final String login;

  @override
  State<_ForgotPasswordPage> createState() => _ForgotPasswordPageState();
}

class _ForgotPasswordPageState extends State<_ForgotPasswordPage>
    with _Running {
  final form = GlobalKey<FormState>();
  late final login = TextEditingController(text: widget.login);
  final code = TextEditingController();
  final password = TextEditingController();
  final repeated = TextEditingController();
  bool requested = false;

  @override
  void dispose() {
    for (final controller in [login, code, password, repeated]) {
      controller.dispose();
    }
    super.dispose();
  }

  Future<void> request() async {
    await widget.api.send('POST', '/api/auth/forgot-password', {
      'login': login.text.trim(),
    });
    requested = true;
  }

  Future<void> reset() async {
    await widget.api.send('POST', '/api/auth/reset-password', {
      'login': login.text.trim(),
      'code': code.text.trim(),
      'newPassword': password.text,
    });
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(
        content: Text('Lozinka je promijenjena. Možete se prijaviti.'),
      ),
    );
    Navigator.pop(context);
  }

  void submit(Future<void> Function() action) {
    if (form.currentState!.validate()) run(action);
  }

  @override
  Widget build(
    BuildContext context,
  ) => _passwordForm('Zaboravljena lozinka', form, [
    ...progress,
    if (!requested) ...[
      const Text('Na email vašeg računa poslat ćemo kod za novu lozinku.'),
      const SizedBox(height: 16),
      TextFormField(
        controller: login,
        maxLength: 254,
        decoration: const InputDecoration(
          labelText: 'Korisničko ime ili email',
        ),
        validator: (text) => (text ?? '').trim().isEmpty
            ? 'Unesite korisničko ime ili email.'
            : null,
      ),
      const SizedBox(height: 16),
      FilledButton(
        onPressed: busy ? null : () => submit(request),
        child: const Text('Pošalji kod'),
      ),
    ] else ...[
      Text(
        'Ako račun „${login.text.trim()}“ postoji, na njegov email stiže kod koji vrijedi 30 minuta.',
      ),
      const SizedBox(height: 16),
      TextFormField(
        controller: code,
        maxLength: 20,
        textCapitalization: TextCapitalization.characters,
        decoration: const InputDecoration(labelText: 'Kod iz emaila'),
        validator: (text) =>
            (text ?? '').trim().isEmpty ? 'Unesite kod iz emaila.' : null,
      ),
      _passwordField(password, 'Nova lozinka', check: _checkNewPassword),
      _passwordField(
        repeated,
        'Ponovite novu lozinku',
        check: (text) => text == password.text ? null : 'Lozinke nisu iste.',
      ),
      const SizedBox(height: 16),
      FilledButton(
        onPressed: busy ? null : () => submit(reset),
        child: const Text('Sačuvaj novu lozinku'),
      ),
      TextButton(
        onPressed: busy
            ? null
            : () => setState(() {
                requested = false;
                error = null;
                code.clear();
              }),
        child: const Text('Zatraži novi kod'),
      ),
    ],
  ]);
}

class _ChangePasswordPage extends StatefulWidget {
  const _ChangePasswordPage({required this.api});
  final Api api;

  @override
  State<_ChangePasswordPage> createState() => _ChangePasswordPageState();
}

class _ChangePasswordPageState extends State<_ChangePasswordPage>
    with _Running {
  final form = GlobalKey<FormState>();
  final current = TextEditingController();
  final password = TextEditingController();
  final repeated = TextEditingController();

  @override
  void dispose() {
    for (final controller in [current, password, repeated]) {
      controller.dispose();
    }
    super.dispose();
  }

  Future<void> save() async {
    await widget.api.send('PUT', '/api/me/password', {
      'currentPassword': current.text,
      'newPassword': password.text,
    });
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(
        content: Text('Lozinka je promijenjena. Ostali uređaji su odjavljeni.'),
      ),
    );
    Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) =>
      _passwordForm('Promjena lozinke', form, [
        ...progress,
        _passwordField(
          current,
          'Trenutna lozinka',
          check: (text) => text.isEmpty ? 'Unesite trenutnu lozinku.' : null,
        ),
        _passwordField(password, 'Nova lozinka', check: _checkNewPassword),
        _passwordField(
          repeated,
          'Ponovite novu lozinku',
          check: (text) => text == password.text ? null : 'Lozinke nisu iste.',
        ),
        const SizedBox(height: 16),
        FilledButton(
          onPressed: busy
              ? null
              : () {
                  if (form.currentState!.validate()) run(save);
                },
          child: const Text('Sačuvaj novu lozinku'),
        ),
      ]);
}
