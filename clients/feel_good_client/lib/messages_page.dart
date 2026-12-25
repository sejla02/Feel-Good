part of 'feel_good_client.dart';

class _MessagesPage extends StatefulWidget {
  const _MessagesPage({
    required this.api,
    required this.bookingId,
    required this.title,
    required this.closed,
  });
  final Api api;
  final int bookingId;
  final String title;
  final bool closed;

  @override
  State<_MessagesPage> createState() => _MessagesPageState();
}

class _MessagesPageState extends State<_MessagesPage> {
  final text = TextEditingController();
  late final Timer poll;
  bool busy = false;
  String? error;
  List<Json> messages = [];
  int page = 1;
  int total = 0;
  String get endpoint =>
      '/api/consultations/bookings/${widget.bookingId}/messages';

  @override
  void initState() {
    super.initState();
    run(() => load(1));
    poll = Timer.periodic(const Duration(seconds: 8), (_) {
      if (widget.api.token != null &&
          page == 1 &&
          ModalRoute.of(context)?.isCurrent == true) {
        run(() => load(1));
      }
    });
  }

  @override
  void dispose() {
    poll.cancel();
    text.dispose();
    super.dispose();
  }

  Future<void> run(Future<void> Function() operation) async {
    if (busy) return;
    busy = true;
    try {
      await operation();
      error = null;
    } catch (failure) {
      error = _problemText(failure);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> load(int next) async {
    final result = await widget.api.send('GET', '$endpoint?page=$next');
    if (!mounted) return;
    messages = (result['items'] as List).cast<Json>().reversed.toList();
    total = result['total'] as int;
    page = next;
  }

  Future<void> send() async {
    final body = text.text.trim();
    if (body.isEmpty) return;
    await run(() async {
      await widget.api.send('POST', endpoint, {'body': body});
      if (mounted && text.text.trim() == body) text.clear();
      await load(1);
    });
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: Text('Poruke · ${widget.title}')),
    body: Padding(
      padding: const EdgeInsets.all(16),
      child: Column(
        children: [
          if (error case final message?)
            Text(
              message,
              style: TextStyle(color: Theme.of(context).colorScheme.error),
            ),
          Expanded(
            child: ListView(
              children: [
                if (messages.isEmpty && !busy)
                  const ListTile(title: Text('Nema poruka.')),
                for (final message in messages)
                  Align(
                    alignment: message['mine'] == true
                        ? Alignment.centerRight
                        : Alignment.centerLeft,
                    child: ConstrainedBox(
                      constraints: const BoxConstraints(maxWidth: 400),
                      child: Card(
                        color: message['mine'] == true
                            ? Theme.of(context).colorScheme.primaryContainer
                            : null,
                        child: Padding(
                          padding: const EdgeInsets.all(12),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(message['body'] as String),
                              const SizedBox(height: 5),
                              Text(
                                _slotTime(message['sentAt'] as String),
                                style: Theme.of(context).textTheme.bodySmall,
                              ),
                            ],
                          ),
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
                onPressed: page * 30 >= total
                    ? null
                    : () => run(() => load(page + 1)),
                child: const Text('Starije'),
              ),
              Text('Stranica $page'),
              TextButton(
                onPressed: page == 1 ? null : () => run(() => load(page - 1)),
                child: const Text('Novije'),
              ),
            ],
          ),
          if (widget.closed)
            const Text('Rezervacija je zatvorena. Slanje poruka nije moguće.')
          else
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  child: TextField(
                    controller: text,
                    maxLength: 2000,
                    maxLines: 3,
                    minLines: 1,
                    enabled: widget.api.token != null,
                    decoration: const InputDecoration(labelText: 'Poruka'),
                  ),
                ),
                const SizedBox(width: 8),
                IconButton(
                  tooltip: 'Pošalji poruku',
                  icon: const Icon(Icons.send),
                  onPressed: widget.api.token == null ? null : send,
                ),
              ],
            ),
        ],
      ),
    ),
  );
}
