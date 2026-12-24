part of 'feel_good_client.dart';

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
      '$route?unreadOnly=$unread&page=$requestedPage',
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
    appBar: AppBar(title: const Text('Obavijesti')),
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
                      leading: Icon(
                        item['readAt'] == null
                            ? Icons.mark_email_unread_outlined
                            : Icons.drafts_outlined,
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
