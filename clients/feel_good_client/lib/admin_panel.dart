part of 'feel_good_client.dart';

/// An administration page. The menu stays next to it, so it has no back arrow.
class _SectionRoute extends MaterialPageRoute<void> {
  _SectionRoute({required super.builder});

  @override
  bool get impliesAppBarDismissal => false;

  @override
  Duration get transitionDuration => Duration.zero;

  @override
  Duration get reverseTransitionDuration => Duration.zero;
}

Widget _adminPanel(_CatalogState state, BuildContext context) {
  final dashboard = state.showDashboard;
  final overview = state.section == null;
  final busy = state.busy;
  final nutrition = state.nutrition;
  final counts = state.catalogTotal;
  final published = state.publishedTotal;

  Widget nav(
    String label,
    IconData icon,
    bool selected,
    VoidCallback action,
  ) => Padding(
    padding: const EdgeInsets.only(bottom: 6),
    // The tile color is painted on this Material, above the violet sidebar.
    child: Material(
      type: MaterialType.transparency,
      child: ListTile(
        selected: selected,
        selectedTileColor: Colors.white,
        selectedColor: _violet,
        iconColor: Colors.white,
        textColor: Colors.white,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(9)),
        leading: Icon(icon, size: 19),
        title: Text(label, style: const TextStyle(fontWeight: FontWeight.w600)),
        onTap: busy ? null : action,
      ),
    ),
  );

  Widget sectionNav(String label, IconData icon, Widget content) => nav(
    label,
    icon,
    state.section == label,
    () => state.openSection(label, content),
  );

  return Scaffold(
    body: Row(
      children: [
        SizedBox(
          width: 232,
          child: ColoredBox(
            color: _violet,
            child: SafeArea(
              child: Padding(
                padding: const EdgeInsets.all(14),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    const Padding(
                      padding: EdgeInsets.fromLTRB(8, 12, 8, 28),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            'Feel Good',
                            style: TextStyle(
                              color: Colors.white,
                              fontSize: 25,
                              fontWeight: FontWeight.bold,
                            ),
                          ),
                          SizedBox(height: 4),
                          Text(
                            'Admin panel',
                            style: TextStyle(color: Colors.white70),
                          ),
                        ],
                      ),
                    ),
                    // Scrolls when the window is too low for every item.
                    Expanded(
                      child: ListView(
                        padding: EdgeInsets.zero,
                        children: [
                          nav(
                            'Kontrolna tabla',
                            Icons.dashboard_outlined,
                            overview && dashboard,
                            state.selectDashboard,
                          ),
                          nav(
                            'Treninzi',
                            Icons.fitness_center,
                            overview && !dashboard && !nutrition,
                            () {
                              state.closeSections();
                              state.selectCatalog(false);
                            },
                          ),
                          nav(
                            'Planovi ishrane',
                            Icons.restaurant_menu,
                            overview && !dashboard && nutrition,
                            () {
                              state.closeSections();
                              state.selectCatalog(true);
                            },
                          ),
                          sectionNav(
                            'Korisnici',
                            Icons.people_outline,
                            _AdminAccounts(api: state.api),
                          ),
                          sectionNav(
                            'Konsultacije',
                            Icons.event_available,
                            _ConsultationsPage(api: state.api, admin: true),
                          ),
                          sectionNav(
                            'Članarine',
                            Icons.credit_card,
                            _AdminPayments(api: state.api),
                          ),
                          sectionNav(
                            'Izvještaji',
                            Icons.picture_as_pdf_outlined,
                            _ReportsPage(api: state.api),
                          ),
                          sectionNav(
                            'Šifarnici',
                            Icons.list_alt,
                            _AdminReferences(api: state.api),
                          ),
                          sectionNav(
                            'Ocjene',
                            Icons.star_outline,
                            _AdminRatings(api: state.api),
                          ),
                          sectionNav(
                            'Postavke',
                            Icons.settings_outlined,
                            _AdminSettings(api: state.api),
                          ),
                        ],
                      ),
                    ),
                    sectionNav(
                      'Lozinka',
                      Icons.lock_outline,
                      _ChangePasswordPage(api: state.api),
                    ),
                    nav('Odjava', Icons.logout, false, state.signOut),
                  ],
                ),
              ),
            ),
          ),
        ),
        Expanded(
          child: Column(
            children: [
              const ColoredBox(
                color: Colors.white,
                child: Padding(
                  padding: EdgeInsets.symmetric(horizontal: 24, vertical: 11),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.end,
                    children: [
                      Text(
                        'Administrator',
                        style: TextStyle(
                          color: _ink,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                      SizedBox(width: 12),
                      CircleAvatar(
                        radius: 16,
                        backgroundColor: Color(0xffeee0ff),
                        foregroundColor: _violet,
                        child: Icon(Icons.person_outline, size: 19),
                      ),
                    ],
                  ),
                ),
              ),
              if (busy)
                const LinearProgressIndicator(minHeight: 2, color: _violet),
              Expanded(
                child: Navigator(
                  key: state.adminNavigator,
                  onDidRemovePage: (_) {},
                  pages: [
                    MaterialPage<void>(
                      child: Material(
                        type: MaterialType.transparency,
                        child: ListView(
                          padding: const EdgeInsets.all(24),
                          children: [
                            Row(
                              children: [
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      Text(
                                        dashboard
                                            ? 'Pregled kontrolne table'
                                            : (nutrition
                                                  ? 'Planovi ishrane'
                                                  : 'Treninzi'),
                                        style: const TextStyle(
                                          fontSize: 26,
                                          color: _ink,
                                          fontWeight: FontWeight.bold,
                                        ),
                                      ),
                                      const SizedBox(height: 5),
                                      Text(
                                        dashboard
                                            ? 'Pregled aktivnosti platforme Feel Good.'
                                            : (nutrition
                                                  ? 'Upravljajte planovima, obrocima i kalorijama.'
                                                  : 'Upravljajte programima vježbanja.'),
                                        style: const TextStyle(color: _muted),
                                      ),
                                    ],
                                  ),
                                ),
                                if (!dashboard)
                                  FilledButton.icon(
                                    style: FilledButton.styleFrom(
                                      backgroundColor: _violet,
                                    ),
                                    onPressed: busy ? null : () => state.edit(),
                                    icon: const Icon(Icons.add),
                                    label: Text(
                                      nutrition
                                          ? 'Kreiraj plan'
                                          : 'Kreiraj program',
                                    ),
                                  ),
                              ],
                            ),
                            if (state.error case final error?)
                              Padding(
                                padding: const EdgeInsets.only(top: 14),
                                child: Text(
                                  error,
                                  style: TextStyle(
                                    color: Theme.of(context).colorScheme.error,
                                  ),
                                ),
                              ),
                            const SizedBox(height: 24),
                            if (dashboard) ...[
                              _PlatformStats(
                                api: state.api,
                                version: state.statsVersion,
                                onSessionEnded: state.refreshSession,
                              ),
                              const SizedBox(height: 28),
                              const Text(
                                'Sadržaj',
                                style: TextStyle(
                                  color: _ink,
                                  fontSize: 18,
                                  fontWeight: FontWeight.bold,
                                ),
                              ),
                              const SizedBox(height: 10),
                              Wrap(
                                spacing: 14,
                                runSpacing: 14,
                                children: [
                                  _metric(
                                    'Planovi ishrane',
                                    state.nutritionTotal,
                                    Icons.restaurant_menu,
                                    const Color(0xffd87426),
                                  ),
                                  _metric(
                                    'Ukupno treninga',
                                    counts,
                                    Icons.fitness_center,
                                    _violet,
                                  ),
                                  _metric(
                                    'Objavljeni treninzi',
                                    published,
                                    Icons.check_circle_outline,
                                    _green,
                                  ),
                                  _metric(
                                    'Nacrti',
                                    counts == null || published == null
                                        ? null
                                        : counts - published,
                                    Icons.edit_note,
                                    const Color(0xff3277d9),
                                  ),
                                ],
                              ),
                              const SizedBox(height: 20),
                              _surface(
                                Padding(
                                  padding: const EdgeInsets.all(20),
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      const Text(
                                        'Raspodjela treninga',
                                        style: TextStyle(
                                          color: _ink,
                                          fontWeight: FontWeight.bold,
                                        ),
                                      ),
                                      const SizedBox(height: 16),
                                      LinearProgressIndicator(
                                        minHeight: 10,
                                        borderRadius: BorderRadius.circular(5),
                                        value:
                                            counts == null ||
                                                published == null ||
                                                counts == 0
                                            ? 0
                                            : published / counts,
                                        color: _green,
                                        backgroundColor: const Color(
                                          0xffe9defb,
                                        ),
                                      ),
                                      const SizedBox(height: 10),
                                      Text(
                                        published == null
                                            ? 'Podaci nisu dostupni.'
                                            : 'Objavljeno: $published od $counts',
                                        style: const TextStyle(color: _muted),
                                      ),
                                    ],
                                  ),
                                ),
                              ),
                            ] else ...[
                              _surface(
                                Padding(
                                  padding: const EdgeInsets.all(12),
                                  child: Row(
                                    children: [
                                      Expanded(
                                        child: TextField(
                                          controller: state.search,
                                          maxLength: 120,
                                          decoration: InputDecoration(
                                            hintText: nutrition
                                                ? 'Pretražite planove ishrane…'
                                                : 'Pretražite treninge…',
                                            prefixIcon: Icon(Icons.search),
                                            border: OutlineInputBorder(),
                                            counterText: '',
                                            isDense: true,
                                          ),
                                          onSubmitted: (_) => state.attempt(
                                            () => state.load(1),
                                          ),
                                        ),
                                      ),
                                      const SizedBox(width: 12),
                                      OutlinedButton(
                                        onPressed: busy
                                            ? null
                                            : () => state.attempt(
                                                () => state.load(1),
                                              ),
                                        child: const Text('Pretraži'),
                                      ),
                                    ],
                                  ),
                                ),
                              ),
                              const SizedBox(height: 12),
                              _catalogFilters(state),
                              const SizedBox(height: 16),
                              if (state.items.isEmpty && !busy)
                                Text(
                                  nutrition
                                      ? 'Nema planova za prikaz.'
                                      : 'Nema treninga za prikaz.',
                                ),
                              LayoutBuilder(
                                builder: (context, box) {
                                  final columns = box.maxWidth >= 940
                                      ? 3
                                      : box.maxWidth >= 550
                                      ? 2
                                      : 1;
                                  final width =
                                      (box.maxWidth - (columns - 1) * 14) /
                                      columns;
                                  return Wrap(
                                    spacing: 14,
                                    runSpacing: 14,
                                    children: [
                                      for (final item in state.items)
                                        SizedBox(
                                          width: width,
                                          child: _workoutCard(state, item),
                                        ),
                                    ],
                                  );
                                },
                              ),
                              const SizedBox(height: 14),
                              Row(
                                mainAxisAlignment:
                                    MainAxisAlignment.spaceBetween,
                                children: [
                                  TextButton(
                                    onPressed: busy || state.page == 1
                                        ? null
                                        : () => state.attempt(
                                            () => state.load(state.page - 1),
                                          ),
                                    child: const Text('Prethodna'),
                                  ),
                                  Text(
                                    'Stranica ${state.page} · ${state.total} ${nutrition ? 'planova' : 'treninga'}',
                                  ),
                                  TextButton(
                                    onPressed:
                                        busy || state.page * 20 >= state.total
                                        ? null
                                        : () => state.attempt(
                                            () => state.load(state.page + 1),
                                          ),
                                    child: const Text('Sljedeća'),
                                  ),
                                ],
                              ),
                            ],
                          ],
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ],
    ),
  );
}

Widget _surface(Widget child) => Material(
  color: Colors.white,
  shape: RoundedRectangleBorder(
    borderRadius: BorderRadius.circular(12),
    side: const BorderSide(color: Color(0xffe5e8ee)),
  ),
  clipBehavior: Clip.antiAlias,
  child: child,
);

Widget _metric(String label, Object? value, IconData icon, Color color) =>
    SizedBox(
      width: 232,
      child: ConstrainedBox(
        constraints: const BoxConstraints(minHeight: 112),
        child: _surface(
          Padding(
            padding: const EdgeInsets.all(16),
            child: Row(
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(label, style: const TextStyle(color: _muted)),
                      const SizedBox(height: 6),
                      FittedBox(
                        fit: BoxFit.scaleDown,
                        child: Text(
                          value?.toString() ?? '—',
                          style: const TextStyle(
                            fontWeight: FontWeight.bold,
                            fontSize: 25,
                            color: _ink,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
                DecoratedBox(
                  decoration: BoxDecoration(
                    color: color,
                    borderRadius: BorderRadius.circular(8),
                  ),
                  child: Padding(
                    padding: const EdgeInsets.all(9),
                    child: Icon(icon, color: Colors.white, size: 20),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );

Widget _workoutCard(_CatalogState state, Json item) {
  final published = item['published'] == true;
  return _surface(
    Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        ColoredBox(
          color: state.nutrition ? const Color(0xffc45f24) : _green,
          child: Padding(
            padding: const EdgeInsets.all(15),
            child: Row(
              children: [
                Icon(
                  state.nutrition
                      ? Icons.restaurant_menu
                      : Icons.fitness_center,
                  color: Colors.white,
                  size: 18,
                ),
                const SizedBox(width: 10),
                Text(
                  published ? 'Objavljen' : 'Nacrt',
                  style: const TextStyle(
                    color: Colors.white,
                    fontWeight: FontWeight.w600,
                  ),
                ),
              ],
            ),
          ),
        ),
        _ContentImage(
          api: state.api,
          nutrition: state.nutrition,
          id: item['id'] as int,
          version: item['imageUpdatedAt'] as String?,
          height: 170,
          radius: 0,
        ),
        Padding(
          padding: const EdgeInsets.all(14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                item['name'] as String,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(
                  color: _ink,
                  fontWeight: FontWeight.bold,
                  fontSize: 16,
                ),
              ),
              const SizedBox(height: 6),
              Text(
                '${_contentSummary(item, state.nutrition)}\n${_contentStats(item)}',
                style: const TextStyle(color: _muted),
              ),
              const SizedBox(height: 8),
              Wrap(
                spacing: 4,
                children: [
                  TextButton(
                    onPressed: state.busy
                        ? null
                        : () => state.attempt(
                            () => state.showWorkout(item['id'] as int),
                          ),
                    child: const Text('Detalji'),
                  ),
                  TextButton(
                    onPressed: state.busy ? null : () => state.edit(item),
                    child: const Text('Uredi'),
                  ),
                  TextButton(
                    onPressed: state.busy || !published
                        ? null
                        : () => state.archive(item),
                    child: const Text('Povuci objavu'),
                  ),
                  TextButton(
                    onPressed: state.busy ? null : () => state.delete(item),
                    child: const Text('Obriši'),
                  ),
                ],
              ),
            ],
          ),
        ),
      ],
    ),
  );
}
