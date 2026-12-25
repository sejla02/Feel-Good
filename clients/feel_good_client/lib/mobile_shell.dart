part of 'feel_good_client.dart';

enum _Tab {
  home('Početna', Icons.home_outlined, Icons.home),
  workouts('Treninzi', Icons.fitness_center_outlined, Icons.fitness_center),
  nutrition('Ishrana', Icons.restaurant_menu_outlined, Icons.restaurant_menu),
  progress('Napredak', Icons.insights_outlined, Icons.insights),
  more('Više', Icons.menu, Icons.menu);

  const _Tab(this.label, this.icon, this.selectedIcon);
  final String label;
  final IconData icon, selectedIcon;
}

/// The mobile application after signing in.
Widget _mobileShell(_CatalogState state, BuildContext context) {
  final member = state.role == 'Member';
  final tabs = [
    if (member) _Tab.home,
    _Tab.workouts,
    _Tab.nutrition,
    if (member) _Tab.progress,
    _Tab.more,
  ];
  final navigation = NavigationBar(
    selectedIndex: tabs.indexOf(state.tab),
    onDestinationSelected: (index) => state.selectTab(tabs[index]),
    destinations: [
      for (final tab in tabs)
        NavigationDestination(
          icon: Icon(tab.icon),
          selectedIcon: Icon(tab.selectedIcon),
          label: tab.label,
        ),
    ],
  );
  if (state.tab == _Tab.progress) {
    return Scaffold(
      body: _ProgressPage(api: state.api, onSessionEnded: state.refreshSession),
      bottomNavigationBar: navigation,
    );
  }
  return Scaffold(
    appBar: AppBar(
      title: Text(state.tab == _Tab.home ? 'Feel Good' : state.tab.label),
      actions: [
        _NoticesButton(
          api: state.api,
          enabled: !state.busy,
          onClosed: state.refreshSession,
        ),
        const SizedBox(width: 8),
      ],
    ),
    bottomNavigationBar: navigation,
    body: Padding(
      padding: const EdgeInsets.symmetric(horizontal: 16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (state.busy) const LinearProgressIndicator(),
          if (state.error case final error?)
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 8),
              child: Text(
                error,
                style: TextStyle(color: Theme.of(context).colorScheme.error),
              ),
            ),
          Expanded(
            child: switch (state.tab) {
              _Tab.home => _HomeOverview(
                api: state.api,
                version: state.statsVersion,
                open: state.openAndReload,
              ),
              _Tab.more => _moreMenu(state),
              _ => _mobileCatalog(state),
            },
          ),
        ],
      ),
    ),
  );
}

Widget _moreMenu(_CatalogState state) {
  final member = state.role == 'Member';
  Widget entry(IconData icon, String title, String text, Widget page) => Card(
    child: ListTile(
      leading: Icon(icon, color: _violet),
      title: Text(title),
      subtitle: Text(text),
      trailing: const Icon(Icons.chevron_right),
      onTap: state.busy ? null : () => state.openAndReload(page),
    ),
  );
  return ListView(
    padding: const EdgeInsets.symmetric(vertical: 8),
    children: [
      entry(
        Icons.person_outline,
        'Profil',
        'Lični podaci, slika i lozinka',
        _AccountPage(api: state.api),
      ),
      if (member)
        entry(
          Icons.directions_run,
          'Aktivnost',
          'Dnevnik treninga i programi koje pratite',
          _ActivityPage(api: state.api),
        ),
      entry(
        Icons.event_available,
        'Konsultacije',
        member
            ? 'Slobodni termini i moje rezervacije'
            : 'Termini i rezervacije',
        _ConsultationsPage(
          api: state.api,
          admin: state.role == 'Admin',
          trainer: state.role == 'Trainer',
        ),
      ),
      if (member) ...[
        entry(
          Icons.star_outline,
          'Preporuke',
          'Sadržaj odabran prema vašim interesima',
          _RecommendationsPage(api: state.api),
        ),
        entry(
          Icons.workspace_premium,
          'Članarina',
          'Premium pristup i uplate',
          _MembershipPage(api: state.api),
        ),
      ],
      const SizedBox(height: 12),
      OutlinedButton.icon(
        icon: const Icon(Icons.logout),
        label: const Text('Odjava'),
        onPressed: state.busy ? null : state.signOut,
      ),
    ],
  );
}

Widget _mobileCatalog(_CatalogState state) {
  final nutrition = state.nutrition;
  final busy = state.busy;
  void find() => state.attempt(() => state.load(1));
  return Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      const SizedBox(height: 4),
      TextField(
        controller: state.search,
        maxLength: 120,
        textInputAction: TextInputAction.search,
        decoration: _searchBox(
          nutrition ? 'Pretraži planove ishrane' : 'Pretraži treninge',
          onSearch: busy ? null : find,
        ),
        onSubmitted: (_) => find(),
      ),
      const SizedBox(height: 10),
      _catalogFilters(state, singleRow: true),
      const SizedBox(height: 6),
      Expanded(
        child: ListView(
          children: [
            if (state.items.isEmpty && !busy)
              ListTile(
                title: Text(
                  nutrition ? 'Nema planova ishrane.' : 'Nema treninga.',
                ),
              ),
            for (final item in state.items)
              Card(
                child: ListTile(
                  leading: _ContentImage(
                    api: state.api,
                    nutrition: nutrition,
                    id: item['id'] as int,
                    version: item['imageUpdatedAt'] as String?,
                  ),
                  title: Text(item['name'] as String),
                  subtitle: Text(
                    "${_contentSummary(item, nutrition)}${item['published'] == false ? ' · Nacrt' : ''}${nutrition ? '\n${_contentStats(item)}' : ''}",
                  ),
                  onTap: busy
                      ? null
                      : () => state.attempt(
                          () => state.showWorkout(item['id'] as int),
                        ),
                ),
              ),
          ],
        ),
      ),
      Row(
        mainAxisAlignment: state.total > 20
            ? MainAxisAlignment.spaceBetween
            : MainAxisAlignment.center,
        children: [
          if (state.total > 20)
            TextButton(
              onPressed: busy || state.page == 1
                  ? null
                  : () => state.attempt(() => state.load(state.page - 1)),
              child: const Text('Prethodna'),
            ),
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 8),
            child: Text(
              'Stranica ${state.page} · ${state.total} ${nutrition ? 'planova' : 'treninga'}',
              style: const TextStyle(color: _muted),
            ),
          ),
          if (state.total > 20)
            TextButton(
              onPressed: busy || state.page * 20 >= state.total
                  ? null
                  : () => state.attempt(() => state.load(state.page + 1)),
              child: const Text('Sljedeća'),
            ),
        ],
      ),
    ],
  );
}
