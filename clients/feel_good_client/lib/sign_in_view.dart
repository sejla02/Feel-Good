part of 'feel_good_client.dart';

/// The first screen of both applications.
class _SignInView extends StatefulWidget {
  const _SignInView(this.state);
  final _CatalogState state;

  @override
  State<_SignInView> createState() => _SignInViewState();
}

class _SignInViewState extends State<_SignInView> {
  bool visible = false;

  void open(Widget page) =>
      Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => page));

  @override
  Widget build(BuildContext context) {
    final state = widget.state;
    final admin = state.widget.admin;
    void submit() => state.attempt(state.signIn);
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 400),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const Center(
                    child: DecoratedBox(
                      decoration: BoxDecoration(
                        color: _violet,
                        borderRadius: BorderRadius.all(Radius.circular(18)),
                      ),
                      child: Padding(
                        padding: EdgeInsets.all(16),
                        child: Icon(
                          Icons.fitness_center,
                          color: Colors.white,
                          size: 34,
                        ),
                      ),
                    ),
                  ),
                  const SizedBox(height: 16),
                  const Text(
                    'Feel Good',
                    textAlign: TextAlign.center,
                    style: TextStyle(
                      color: _ink,
                      fontSize: 28,
                      fontWeight: FontWeight.bold,
                    ),
                  ),
                  const SizedBox(height: 4),
                  Text(
                    admin
                        ? 'Admin panel'
                        : 'Treninzi, ishrana i napredak na jednom mjestu',
                    textAlign: TextAlign.center,
                    style: const TextStyle(color: _muted),
                  ),
                  const SizedBox(height: 24),
                  _surface(
                    Padding(
                      padding: const EdgeInsets.all(20),
                      child: _outlinedFields(
                        context,
                        Column(
                          crossAxisAlignment: CrossAxisAlignment.stretch,
                          children: [
                            if (state.error case final error?)
                              Padding(
                                padding: const EdgeInsets.only(bottom: 16),
                                child: Text(
                                  error,
                                  style: TextStyle(
                                    color: Theme.of(context).colorScheme.error,
                                  ),
                                ),
                              ),
                            TextField(
                              controller: state.username,
                              textInputAction: TextInputAction.next,
                              autocorrect: false,
                              decoration: const InputDecoration(
                                labelText: 'Korisničko ime',
                                prefixIcon: Icon(Icons.person_outline),
                              ),
                            ),
                            const SizedBox(height: 14),
                            TextField(
                              controller: state.password,
                              obscureText: !visible,
                              onSubmitted: (_) => submit(),
                              decoration: InputDecoration(
                                labelText: 'Lozinka',
                                prefixIcon: const Icon(Icons.lock_outline),
                                suffixIcon: IconButton(
                                  tooltip: visible
                                      ? 'Sakrij lozinku'
                                      : 'Prikaži lozinku',
                                  icon: Icon(
                                    visible
                                        ? Icons.visibility_off_outlined
                                        : Icons.visibility_outlined,
                                  ),
                                  onPressed: () =>
                                      setState(() => visible = !visible),
                                ),
                              ),
                            ),
                            const SizedBox(height: 18),
                            FilledButton(
                              style: FilledButton.styleFrom(
                                minimumSize: const Size.fromHeight(48),
                              ),
                              onPressed: state.busy ? null : submit,
                              child: const Text('Prijavi se'),
                            ),
                            if (state.busy)
                              const Padding(
                                padding: EdgeInsets.only(top: 12),
                                child: LinearProgressIndicator(),
                              ),
                            const SizedBox(height: 6),
                            TextButton(
                              onPressed: state.busy
                                  ? null
                                  : () => open(
                                      _ForgotPasswordPage(
                                        api: state.api,
                                        login: state.username.text.trim(),
                                      ),
                                    ),
                              child: const Text('Zaboravljena lozinka?'),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                  if (!admin) ...[
                    const SizedBox(height: 12),
                    TextButton(
                      onPressed: state.busy
                          ? null
                          : () => open(
                              _AccountPage(api: state.api, registration: true),
                            ),
                      child: const Text('Nemate račun? Kreirajte ga'),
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
}
