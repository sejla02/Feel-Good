part of 'feel_good_client.dart';

const _noticeKinds = ['Sve', 'Konsultacije', 'Uplate', 'Novi sadržaj'];

/// Opens the notices and shows how many are unread, checked every half minute.
class _NoticesChip extends StatefulWidget {
  const _NoticesChip({required this.api, this.enabled = true, this.onClosed});
  final Api api;
  final bool enabled;
  final VoidCallback? onClosed;

  @override
  State<_NoticesChip> createState() => _NoticesChipState();
}

class _NoticesChipState extends State<_NoticesChip> {
  late final Timer poll;
  int unread = 0;

  @override
  void initState() {
    super.initState();
    count();
    poll = Timer.periodic(const Duration(seconds: 30), (_) => count());
  }

  @override
  void dispose() {
    poll.cancel();
    super.dispose();
  }

  Future<void> count() async {
    if (widget.api.token == null) return;
    try {
      final result = await widget.api.send(
        'GET',
        '/api/me/notices?unreadOnly=true&size=1',
      );
      if (mounted) setState(() => unread = result['total'] as int);
    } catch (_) {
      // The next check or any other action reports a lasting problem.
    }
  }

  Future<void> open() async {
    await Navigator.of(context).push(
      MaterialPageRoute<void>(builder: (_) => _NoticesPage(api: widget.api)),
    );
    if (!mounted) return;
    widget.onClosed?.call();
    await count();
  }

  @override
  Widget build(BuildContext context) => Badge.count(
    count: unread,
    isLabelVisible: unread > 0,
    child: ActionChip(
      avatar: const Icon(Icons.notifications_outlined, size: 18),
      label: const Text('Obavijesti'),
      onPressed: widget.enabled ? open : null,
    ),
  );
}

class _NoticesPage extends StatefulWidget {
  const _NoticesPage({required this.api});
  final Api api;

  @override
  State<_NoticesPage> createState() => _NoticesPageState();
}

class _NoticesPageState extends State<_NoticesPage> {
  static const route = '/api/me/notices';
  late final Timer poll;
  List<Json> notices = [];
  bool busy = false;
  bool unread = false;
  String? error;
  int total = 0;
  int? kind;
  int page = 1;

  @override
  void initState() {
    super.initState();
    run(() => load(1));
    poll = Timer.periodic(const Duration(seconds: 10), (_) {
      if (widget.api.token != null &&
          ModalRoute.of(context)?.isCurrent == true) {
        run(() => load(page), background: true);
      }
    });
  }

  @override
  void dispose() {
    poll.cancel();
    super.dispose();
  }

  Future<void> run(
    Future<void> Function() operation, {
    bool background = false,
  }) async {
    if (busy) return;
    busy = true;
    if (!background) setState(() => error = null);
    try {
      await operation();
      error = null;
    } catch (failure) {
      error = failure.toString();
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> load(int requestedPage) async {
    final result = await widget.api.send(
      'GET',
      '$route?unreadOnly=$unread&page=$requestedPage${kind == null ? '' : '&kind=$kind'}',
    );
    if (!mounted) return;
    final rows = (result['items'] as List).cast<Json>();
    if (rows.isEmpty && requestedPage > 1) {
      await load(requestedPage - 1);
      return;
    }
    notices = rows;
    total = result['total'] as int;
    page = requestedPage;
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: const Text('Obavijesti'),
      actions: [
        TextButton(
          onPressed: widget.api.token == null || busy
              ? null
              : () => run(() async {
                  await widget.api.send('PUT', '$route/read');
                  await load(page);
                }),
          child: const Text('Označi sve pročitanim'),
        ),
      ],
    ),
    body: Padding(
      padding: const EdgeInsets.all(16),
      child: Column(
        children: [
          SwitchListTile(
            title: const Text('Samo nepročitane'),
            value: unread,
            onChanged: widget.api.token == null
                ? null
                : (value) => run(() async {
                    unread = value;
                    await load(1);
                  }),
          ),
          Wrap(
            spacing: 8,
            children: [
              for (final (index, label) in _noticeKinds.indexed)
                ChoiceChip(
                  label: Text(label),
                  selected: (kind ?? 0) == index,
                  onSelected: widget.api.token == null || busy
                      ? null
                      : (_) => run(() async {
                          kind = index == 0 ? null : index;
                          await load(1);
                        }),
                ),
            ],
          ),
          if (error case final message?)
            Text(
              message,
              style: TextStyle(color: Theme.of(context).colorScheme.error),
            ),
          Expanded(
            child: ListView(
              children: [
                if (notices.isEmpty && !busy)
                  const ListTile(title: Text('Nema obavijesti.')),
                for (final item in notices)
                  Card(
                    child: ListTile(
                      leading: item['contentId'] == null
                          ? Icon(
                              item['readAt'] == null
                                  ? Icons.mark_email_unread_outlined
                                  : Icons.drafts_outlined,
                            )
                          : Badge(
                              isLabelVisible: item['readAt'] == null,
                              child: _ContentImage(
                                api: widget.api,
                                nutrition: item['contentKind'] == 2,
                                id: item['contentId'] as int,
                                version: item['imageUpdatedAt'] as String?,
                              ),
                            ),
                      title: Text(item['title'] as String),
                      subtitle: Text(
                        "${item['body']}\n${_slotTime(item['at'] as String)}",
                      ),
                      trailing:
                          item['readAt'] != null || widget.api.token == null
                          ? null
                          : IconButton(
                              tooltip: 'Označi pročitanom',
                              icon: const Icon(Icons.done),
                              onPressed: () => run(() async {
                                await widget.api.send(
                                  'PUT',
                                  "$route/${item['id']}/read",
                                );
                                await load(page);
                              }),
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
                onPressed: page == 1 || widget.api.token == null
                    ? null
                    : () => run(() => load(page - 1)),
                child: const Text('Prethodna'),
              ),
              Text('Stranica $page'),
              TextButton(
                onPressed: page * 20 >= total || widget.api.token == null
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
