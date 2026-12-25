import "dart:async";
import 'dart:convert';
import 'dart:ui' as ui;
import 'package:file_selector/file_selector.dart';
import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;
import 'package:url_launcher/url_launcher.dart';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:pdf/pdf.dart';
import 'package:pdf/widgets.dart' as pw;
import 'package:printing/printing.dart';

part 'admin_panel.dart';
part 'administration_page.dart';
part 'progress_page.dart';
part 'accounts_page.dart';
part 'activity_page.dart';
part 'content_details.dart';
part 'content_image.dart';
part 'home_page.dart';
part 'membership_page.dart';
part 'consultations_page.dart';
part 'notices_page.dart';
part 'passwords_page.dart';
part 'reports_page.dart';
part 'messages_page.dart';
part 'recommendations_page.dart';
part 'reference_page.dart';

const _roles = {
  'Admin': 'Administrator',
  'Trainer': 'Trener',
  'Member': 'Član',
};

typedef Json = Map<String, dynamic>;

class ApiException implements Exception {
  const ApiException(this.message, {this.status});
  final String message;
  final int? status;
  @override
  String toString() => message;
}

class Api {
  final _http = http.Client();
  String? token;

  Future<Json> send(String method, String path, [Json? data]) async {
    final response = await _send(method, path, (request) {
      if (data == null) return;
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(data);
    });
    return response.bodyBytes.isEmpty
        ? {}
        : jsonDecode(utf8.decode(response.bodyBytes)) as Json;
  }

  /// Reads every page of a list, for choices in forms.
  Future<List<Json>> all(String path) async {
    final items = <Json>[];
    for (var page = 1; ; page++) {
      final result = await send('GET', '$path?size=100&page=$page');
      final rows = (result['items'] as List).cast<Json>();
      items.addAll(rows);
      if (rows.isEmpty || items.length >= (result['total'] as int))
        return items;
    }
  }

  final _pictures = <String, Future<Uint8List>>{};

  /// Keeps recently shown pictures. A changed picture has a new [version].
  Future<Uint8List> picture(String path, String version) {
    final key = '$path?$version';
    if (_pictures[key] case final known?) return known;
    if (_pictures.length >= 80) _pictures.remove(_pictures.keys.first);
    final loading = bytes(path);
    _pictures[key] = loading;
    // Try again the next time the picture is shown.
    loading.then<void>((_) {}, onError: (_) => _pictures.remove(key));
    return loading;
  }

  Future<Uint8List> bytes(String path) async =>
      (await _send('GET', path)).bodyBytes;

  /// The signed-in user's picture, or null when none is set.
  Future<Uint8List?> photo() async {
    try {
      final content = await bytes('/api/me/photo');
      return content.isEmpty ? null : content;
    } on ApiException catch (error) {
      if (error.status == 404) return null;
      rethrow;
    }
  }

  Future<void> upload(String path, Uint8List content) =>
      _send('PUT', path, (request) {
        request.headers['Content-Type'] = 'application/octet-stream';
        request.bodyBytes = content;
      });

  Future<http.Response> _send(
    String method,
    String path, [
    void Function(http.Request request)? prepare,
  ]) async {
    const configuredBase = String.fromEnvironment('API_BASE_URL');
    final base = configuredBase.isEmpty && kIsWeb
        ? Uri.base.origin
        : configuredBase;
    if (base.isEmpty)
      throw const FormatException(
        'Aplikacija je pokrenuta bez adrese servera (API_BASE_URL).',
      );
    final request = http.Request(method, Uri.parse('$base$path'));
    if (token != null) request.headers['Authorization'] = 'Bearer $token';
    prepare?.call(request);
    final response = await _request(
      request,
    ).timeout(const Duration(seconds: 15));
    if (response.statusCode == 401 && token != null) {
      token = null;
      throw const ApiException('Sesija je istekla. Prijavite se ponovo.');
    }
    if (response.statusCode == 401)
      throw const ApiException('Provjerite korisničko ime i lozinku.');
    if (response.statusCode >= 400) {
      if (response.headers['content-type']?.contains('json') == true &&
          response.bodyBytes.isNotEmpty) {
        final body = jsonDecode(utf8.decode(response.bodyBytes));
        if (body case {'detail': final String detail})
          throw ApiException(detail);
        if (body case {
          'errors': final Map<String, dynamic> errors,
        } when errors.isNotEmpty)
          throw ApiException((errors.values.first as List).first as String);
      }
      throw ApiException(
        'Zahtjev nije uspio (HTTP ${response.statusCode}).',
        status: response.statusCode,
      );
    }
    return response;
  }

  Future<http.Response> _request(http.Request request) async =>
      http.Response.fromStream(await _http.send(request));

  void close() => _http.close();
}

class FeelGoodApp extends StatefulWidget {
  const FeelGoodApp({super.key, required this.admin});
  final bool admin;

  @override
  State<FeelGoodApp> createState() => _FeelGoodAppState();
}

class _FeelGoodAppState extends State<FeelGoodApp> with WidgetsBindingObserver {
  /// True after the payment page opened the app, until the result is shown.
  late final paymentReturn = ValueNotifier(
    _isPaymentLink(
      Uri.tryParse(WidgetsBinding.instance.platformDispatcher.defaultRouteName),
    ),
  );

  static bool _isPaymentLink(Uri? link) =>
      link?.scheme == 'feelgood' && link?.host == 'payment';

  @override
  void initState() {
    super.initState();
    // Registered before the navigator, which does not know this address.
    WidgetsBinding.instance.addObserver(this);
  }

  @override
  Future<bool> didPushRouteInformation(
    RouteInformation routeInformation,
  ) async {
    if (!_isPaymentLink(routeInformation.uri)) return false;
    paymentReturn.value = true;
    return true;
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    paymentReturn.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final home = _Catalog(admin: widget.admin, paymentReturn: paymentReturn);
    return MaterialApp(
      title: 'Feel Good',
      locale: const Locale('bs'),
      supportedLocales: const [Locale('bs')],
      localizationsDelegates: GlobalMaterialLocalizations.delegates,
      home: home,
      onGenerateInitialRoutes: (_) => [
        MaterialPageRoute<void>(builder: (_) => home),
      ],
    );
  }
}

class _Catalog extends StatefulWidget {
  const _Catalog({required this.admin, required this.paymentReturn});
  final bool admin;
  final ValueNotifier<bool> paymentReturn;
  @override
  State<_Catalog> createState() => _CatalogState();
}

class _CatalogState extends State<_Catalog> {
  @override
  void initState() {
    super.initState();
    widget.paymentReturn.addListener(showPayment);
  }

  /// Opens the membership page after a payment. Waits for sign-in if needed.
  void showPayment() {
    if (!widget.paymentReturn.value || api.token == null) return;
    widget.paymentReturn.value = false;
    // An open membership page checks the payment itself.
    if (role == 'Member' && _MembershipPageState.open == 0) {
      openMembership(returned: true);
    }
  }

  Future<void> openMembership({bool returned = false}) =>
      openAndReload(_MembershipPage(api: api, returned: returned));

  final api = Api();
  final username = TextEditingController();
  final password = TextEditingController();
  final search = TextEditingController();
  List<Json> items = [];
  int page = 1;
  int total = 0;
  int? catalogTotal;
  int? publishedTotal;
  bool showDashboard = true;
  String? role;
  bool nutrition = false;

  /// Members start with their overview instead of the catalog.
  bool home = false;
  int? nutritionTotal;
  final filters = <String, int>{};
  String get catalogRoute =>
      nutrition ? '/api/nutrition-plans' : '/api/workouts';

  void selectCatalog(bool plans) {
    attempt(() async {
      nutrition = plans;
      home = false;
      showDashboard = false;
      items = [];
      total = 0;
      page = 1;
      search.clear();
      filters.clear();
      await load(1);
    });
  }

  /// Changes when the numbers on the dashboard may be out of date.
  int statsVersion = 0;

  void refreshSession() => setState(() => statsVersion++);

  void selectDashboard(bool selected) =>
      setState(() => showDashboard = selected);
  bool busy = false;
  String? error;

  Future<void> attempt(Future<void> Function() action) async {
    if (busy) return;
    setState(() {
      busy = true;
      error = null;
    });
    try {
      await action();
    } catch (problem) {
      if (mounted)
        error = problem is http.ClientException || problem is TimeoutException
            ? 'Server nije dostupan. Provjerite da li je Feel Good API pokrenut.'
            : problem.toString();
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> load(int number) async {
    final query = Uri(
      queryParameters: {
        'search': search.text.trim(),
        'page': '$number',
        for (final MapEntry(:key, :value) in filters.entries)
          if (value > 0) key: '$value',
      },
    ).query;
    final list = await api.send('GET', '$catalogRoute?$query');
    items = (list['items'] as List).cast<Json>();
    total = list['total'] as int;
    page = number;
    if (widget.admin) {
      final counts = await api.send('GET', '/api/workouts/summary');
      catalogTotal = counts['total'] as int;
      publishedTotal = counts['published'] as int;
      final plans = await api.send('GET', '/api/nutrition-plans/summary');
      nutritionTotal = plans['total'] as int;
    }
  }

  Future<void> signIn() async {
    final result = await api.send('POST', '/api/auth/login', {
      'username': username.text.trim(),
      'password': password.text,
    });
    api.token = result['token'] as String;
    password.clear();
    role = result['role'] as String;
    if (widget.admin && role != 'Admin' && role != 'Trainer') {
      try {
        await api.send('POST', '/api/auth/logout');
      } finally {
        api.token = null;
      }
      throw const ApiException(
        'Za desktop aplikaciju potreban je račun administratora ili trenera.',
      );
    }
    showDashboard = true;
    nutrition = false;
    home = !widget.admin && role == 'Member';
    search.clear();
    filters.clear();
    if (!widget.admin || role == 'Admin') await load(1);
    if (mounted) showPayment();
  }

  /// Opens a page whose changes can affect the list below it.
  Future<void> openAndReload(Widget content) async {
    await Navigator.of(
      context,
    ).push(MaterialPageRoute<void>(builder: (_) => content));
    if (!mounted) return;
    if (api.token == null) {
      setState(() {});
    } else {
      statsVersion++;
      await attempt(() => load(page));
    }
  }

  Future<void> showWorkout(int id) async {
    final changed = await _showCatalogDetails(
      context,
      api: api,
      id: id,
      nutrition: nutrition,
      member: role == 'Member',
    );
    if (changed && mounted) await load(page);
  }

  Future<void> edit([Json? item]) async {
    final input = await showDialog<Json>(
      context: context,
      builder: (_) =>
          _WorkoutEditor(api: api, item: item, nutrition: nutrition),
    );
    if (!mounted || input == null) return;
    await attempt(() async {
      final picture = input.remove('picture') as Uint8List?;
      final removePicture = input.remove('removePicture') == true;
      final saved = await api.send(
        item == null ? 'POST' : 'PUT',
        item == null ? catalogRoute : '$catalogRoute/${item['id']}',
        input,
      );
      final path = _contentImagePath(
        nutrition,
        (item?['id'] ?? saved['id']) as int,
      );
      try {
        if (picture != null) {
          await api.upload(path, picture);
        } else if (removePicture) {
          await api.send('DELETE', path);
        }
      } finally {
        // The content itself is saved even when its picture is not.
        await load(1);
      }
    });
  }

  Future<void> archive(Json item) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(
          nutrition ? 'Povući objavu plana?' : 'Povući objavu treninga?',
        ),
        content: const Text('Članovi ga više neće vidjeti u katalogu.'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Odustani'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Povuci objavu'),
          ),
        ],
      ),
    );
    if (confirmed == true && mounted)
      await attempt(() async {
        await api.send('PUT', '$catalogRoute/${item['id']}/published', {
          'published': false,
        });
        await load(page);
      });
  }

  Future<void> delete(Json item) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(nutrition ? 'Obrisati plan?' : 'Obrisati trening?'),
        content: Text(
          '„${item['name']}“ više se neće prikazivati ni članovima ni u admin panelu.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Odustani'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Obriši'),
          ),
        ],
      ),
    );
    if (confirmed == true && mounted)
      await attempt(() async {
        await api.send('DELETE', '$catalogRoute/${item['id']}');
        await load(items.length == 1 && page > 1 ? page - 1 : page);
      });
  }

  @override
  void dispose() {
    widget.paymentReturn.removeListener(showPayment);
    api.close();
    username.dispose();
    password.dispose();
    search.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    if (widget.admin && api.token != null && role == 'Trainer') {
      return _ConsultationsPage(
        api: api,
        admin: false,
        trainer: true,
        onLogout: () => attempt(() async {
          await api.send('POST', '/api/auth/logout');
          api.token = null;
        }),
      );
    }
    if (widget.admin && api.token != null) return _adminPanel(this, context);
    return Scaffold(
      appBar: AppBar(
        title: Text(widget.admin ? 'Feel Good Admin' : 'Feel Good'),
        actions: [
          if (api.token != null)
            TextButton(
              onPressed: busy
                  ? null
                  : () => attempt(() async {
                      await api.send('POST', '/api/auth/logout');
                      api.token = null;
                      items = [];
                    }),
              child: const Text('Odjava'),
            ),
        ],
      ),
      body: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (busy) const LinearProgressIndicator(),
            if (error != null)
              Text(
                error!,
                style: TextStyle(color: Theme.of(context).colorScheme.error),
              ),
            if (api.token == null) ...[
              TextField(
                controller: username,
                decoration: const InputDecoration(labelText: 'Korisničko ime'),
              ),
              TextField(
                controller: password,
                obscureText: true,
                decoration: const InputDecoration(labelText: 'Lozinka'),
              ),
              FilledButton(
                onPressed: busy ? null : () => attempt(signIn),
                child: const Text('Prijavi se'),
              ),
              TextButton(
                onPressed: busy
                    ? null
                    : () => Navigator.of(context).push(
                        MaterialPageRoute<void>(
                          builder: (_) => _ForgotPasswordPage(
                            api: api,
                            login: username.text.trim(),
                          ),
                        ),
                      ),
                child: const Text('Zaboravljena lozinka?'),
              ),
              if (!widget.admin)
                TextButton(
                  onPressed: busy
                      ? null
                      : () => Navigator.of(context).push(
                          MaterialPageRoute<void>(
                            builder: (_) =>
                                _AccountPage(api: api, registration: true),
                          ),
                        ),
                  child: const Text('Kreiraj račun'),
                ),
            ] else ...[
              Wrap(
                spacing: 12,
                children: [
                  if (role == 'Member')
                    ChoiceChip(
                      label: const Text('Početna'),
                      selected: home,
                      onSelected: busy
                          ? null
                          : (_) => setState(() => home = true),
                    ),
                  ChoiceChip(
                    label: const Text('Treninzi'),
                    selected: !home && !nutrition,
                    onSelected: busy ? null : (_) => selectCatalog(false),
                  ),
                  ChoiceChip(
                    label: const Text('Ishrana'),
                    selected: !home && nutrition,
                    onSelected: busy ? null : (_) => selectCatalog(true),
                  ),
                  if (role == 'Member')
                    ActionChip(
                      avatar: const Icon(Icons.star_outline, size: 18),
                      label: const Text('Preporuke'),
                      onPressed: busy
                          ? null
                          : () async {
                              await Navigator.of(context).push(
                                MaterialPageRoute<void>(
                                  builder: (_) =>
                                      _RecommendationsPage(api: api),
                                ),
                              );
                              if (mounted) refreshSession();
                            },
                    ),
                  ActionChip(
                    avatar: const Icon(Icons.person_outline, size: 18),
                    label: const Text('Profil'),
                    onPressed: busy
                        ? null
                        : () async {
                            await Navigator.of(context).push(
                              MaterialPageRoute<void>(
                                builder: (_) => _AccountPage(api: api),
                              ),
                            );
                            if (mounted) setState(() {});
                          },
                  ),
                  _NoticesChip(
                    api: api,
                    enabled: !busy,
                    onClosed: refreshSession,
                  ),
                  ActionChip(
                    avatar: const Icon(Icons.event_available, size: 18),
                    label: const Text('Konsultacije'),
                    onPressed: busy
                        ? null
                        : () async {
                            await Navigator.of(context).push(
                              MaterialPageRoute<void>(
                                builder: (_) => _ConsultationsPage(
                                  api: api,
                                  admin: role == 'Admin',
                                  trainer: role == 'Trainer',
                                ),
                              ),
                            );
                            if (mounted) refreshSession();
                          },
                  ),
                  if (role == 'Member')
                    ActionChip(
                      avatar: const Icon(Icons.workspace_premium, size: 18),
                      label: const Text('Članarina'),
                      onPressed: busy ? null : openMembership,
                    ),
                  if (role == 'Member')
                    ActionChip(
                      avatar: const Icon(Icons.directions_run, size: 18),
                      label: const Text('Aktivnost'),
                      onPressed: busy
                          ? null
                          : () => openAndReload(_ActivityPage(api: api)),
                    ),
                  if (role == 'Member')
                    ActionChip(
                      avatar: const Icon(Icons.insights, size: 18),
                      label: const Text('Napredak'),
                      onPressed: busy
                          ? null
                          : () async {
                              await Navigator.of(context).push(
                                MaterialPageRoute<void>(
                                  builder: (_) => _ProgressPage(api: api),
                                ),
                              );
                              if (mounted) refreshSession();
                            },
                    ),
                ],
              ),
              if (home)
                Expanded(
                  child: _HomeOverview(
                    api: api,
                    version: statsVersion,
                    open: openAndReload,
                  ),
                )
              else ...[
                TextField(
                  controller: search,
                  maxLength: 120,
                  decoration: InputDecoration(
                    labelText: nutrition
                        ? 'Pretraži planove ishrane'
                        : 'Pretraži treninge',
                  ),
                  onSubmitted: (_) => attempt(() => load(1)),
                ),
                _catalogFilters(this),
                FilledButton(
                  onPressed: busy ? null : () => attempt(() => load(1)),
                  child: const Text('Pretraži'),
                ),
                if (widget.admin)
                  OutlinedButton(
                    onPressed: busy ? null : () => edit(),
                    child: const Text('Novi trening'),
                  ),
                Expanded(
                  child: ListView(
                    children: [
                      if (items.isEmpty && !busy)
                        ListTile(
                          title: Text(
                            nutrition
                                ? 'Nema planova ishrane.'
                                : 'Nema treninga.',
                          ),
                        ),
                      for (final item in items)
                        ListTile(
                          leading: _ContentImage(
                            api: api,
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
                              : () => attempt(
                                  () => showWorkout(item['id'] as int),
                                ),
                          trailing: widget.admin
                              ? Wrap(
                                  children: [
                                    IconButton(
                                      tooltip: 'Uredi',
                                      onPressed: busy ? null : () => edit(item),
                                      icon: const Icon(Icons.edit),
                                    ),
                                    IconButton(
                                      tooltip: 'Povuci objavu',
                                      onPressed:
                                          busy || item['published'] == false
                                          ? null
                                          : () => archive(item),
                                      icon: const Icon(Icons.archive),
                                    ),
                                  ],
                                )
                              : null,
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
                          : () => attempt(() => load(page - 1)),
                      child: const Text('Prethodna'),
                    ),
                    Text(
                      nutrition
                          ? 'Stranica $page · $total planova'
                          : 'Stranica $page · $total treninga',
                    ),
                    TextButton(
                      onPressed: busy || page * 20 >= total
                          ? null
                          : () => attempt(() => load(page + 1)),
                      child: const Text('Sljedeća'),
                    ),
                  ],
                ),
              ],
            ],
          ],
        ),
      ),
    );
  }
}

class _WorkoutEditor extends StatefulWidget {
  const _WorkoutEditor({required this.api, this.item, required this.nutrition});
  final Api api;
  final bool nutrition;
  final Json? item;
  @override
  State<_WorkoutEditor> createState() => _WorkoutEditorState();
}

class _WorkoutEditorState extends State<_WorkoutEditor> {
  final form = GlobalKey<FormState>();
  late final name = TextEditingController(
    text: widget.item?['name'] as String?,
  );
  late final description = TextEditingController(
    text: widget.item?['description'] as String?,
  );
  late final duration = TextEditingController(
    text: widget.item?[widget.nutrition ? 'durationDays' : 'durationMinutes']
        ?.toString(),
  );
  late final calories = TextEditingController(
    text: widget.item?[widget.nutrition ? 'dailyCalories' : 'calories']
        ?.toString(),
  );
  late final meals = TextEditingController(
    text: widget.item?['mealSchedule'] as String?,
  );
  late bool published = widget.item?['published'] as bool? ?? false;
  late bool premium = widget.item?['premium'] as bool? ?? false;
  late int? type =
      widget.item?[widget.nutrition ? 'dietTypeId' : 'typeId'] as int?;
  late int? difficulty = widget.item?['difficulty'] as int?;
  late int? goal = widget.item?['goalId'] as int?;
  Uint8List? picture;
  bool removePicture = false;
  String? pictureError;
  late final List<_MealFields> mealFields = [
    if (widget.nutrition)
      for (final meal in widget.item?['meals'] as List? ?? const [])
        _MealFields(meal as Json),
  ];

  @override
  void dispose() {
    name.dispose();
    description.dispose();
    duration.dispose();
    calories.dispose();
    meals.dispose();
    for (final meal in mealFields) {
      meal.dispose();
    }
    super.dispose();
  }

  Future<void> choosePicture() async {
    setState(() => pictureError = null);
    try {
      final chosen = await _pickPicture(960);
      if (chosen != null && mounted) setState(() => picture = chosen);
    } catch (failure) {
      if (mounted) setState(() => pictureError = failure.toString());
    }
  }

  Widget pictureField() {
    final version = removePicture
        ? null
        : widget.item?['imageUpdatedAt'] as String?;
    return Column(
      children: [
        if (picture case final chosen?)
          ClipRRect(
            borderRadius: BorderRadius.circular(8),
            child: Image.memory(
              chosen,
              width: 240,
              height: 135,
              fit: BoxFit.cover,
            ),
          )
        else
          _ContentImage(
            api: widget.api,
            nutrition: widget.nutrition,
            id: widget.item?['id'] as int?,
            version: version,
            width: 240,
            height: 135,
          ),
        Wrap(
          children: [
            TextButton.icon(
              icon: const Icon(Icons.photo_outlined),
              label: const Text('Odaberi sliku'),
              onPressed: choosePicture,
            ),
            if (picture != null || version != null)
              TextButton.icon(
                icon: const Icon(Icons.delete_outline),
                label: const Text('Ukloni sliku'),
                onPressed: () => setState(() {
                  removePicture = widget.item?['imageUpdatedAt'] != null;
                  picture = null;
                }),
              ),
          ],
        ),
        if (pictureError case final message?)
          Text(
            message,
            style: TextStyle(color: Theme.of(context).colorScheme.error),
          ),
      ],
    );
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(
      widget.nutrition
          ? (widget.item == null ? 'Novi plan ishrane' : 'Uredi plan ishrane')
          : (widget.item == null ? 'Novi trening' : 'Uredi trening'),
    ),
    content: SingleChildScrollView(
      child: Form(
        key: form,
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            pictureField(),
            TextFormField(
              controller: name,
              maxLength: 120,
              decoration: const InputDecoration(labelText: 'Naziv'),
              validator: (text) =>
                  text!.trim().isEmpty ? 'Unesite naziv.' : null,
            ),
            TextFormField(
              controller: description,
              maxLength: 4000,
              maxLines: 4,
              decoration: const InputDecoration(labelText: 'Opis'),
              validator: (text) =>
                  text!.trim().isEmpty ? 'Unesite opis.' : null,
            ),
            TextFormField(
              controller: duration,
              keyboardType: TextInputType.number,
              decoration: InputDecoration(
                labelText: widget.nutrition
                    ? 'Trajanje u danima'
                    : 'Trajanje u minutama',
              ),
              validator: (text) {
                final minutes = int.tryParse(text ?? '');
                final limit = widget.nutrition ? 365 : 1440;
                return minutes == null || minutes < 1 || minutes > limit
                    ? 'Unesite broj od 1 do $limit.'
                    : null;
              },
            ),
            _referenceChoice(
              widget.api,
              widget.nutrition ? _dietTypesPath : _workoutTypesPath,
              widget.nutrition ? 'Vrsta ishrane' : 'Vrsta treninga',
              type,
              (value) => type = value,
              required: true,
            ),
            if (!widget.nutrition) ...[
              _choice(
                'Nivo',
                _difficulties,
                difficulty,
                (value) => difficulty = value,
                required: true,
              ),
              TextFormField(
                controller: calories,
                keyboardType: TextInputType.number,
                decoration: const InputDecoration(
                  labelText: 'Potrošnja (kcal)',
                ),
                validator: (text) {
                  if (text!.trim().isEmpty) return null;
                  final value = int.tryParse(text.trim());
                  return value == null || value < 1 || value > 5000
                      ? 'Unesite 1 do 5000 kcal.'
                      : null;
                },
              ),
            ],
            _referenceChoice(
              widget.api,
              _goalsPath,
              'Cilj',
              goal,
              (value) => goal = value,
            ),
            if (widget.nutrition) ...[
              TextFormField(
                controller: calories,
                keyboardType: TextInputType.number,
                decoration: const InputDecoration(
                  labelText: 'Dnevni unos kalorija',
                ),
                validator: (text) {
                  final value = int.tryParse(text ?? '');
                  return value == null || value < 1 || value > 10000
                      ? 'Unesite 1 do 10000 kcal.'
                      : null;
                },
              ),
              TextFormField(
                controller: meals,
                maxLength: 4000,
                maxLines: 3,
                decoration: const InputDecoration(labelText: 'Raspored obroka'),
                validator: (text) =>
                    text!.trim().isEmpty ? 'Unesite raspored obroka.' : null,
              ),
            ],
            if (widget.nutrition) ...[
              for (final meal in mealFields)
                meal.build(() {
                  setState(() => mealFields.remove(meal));
                  WidgetsBinding.instance.addPostFrameCallback(
                    (_) => meal.dispose(),
                  );
                }),
              if (mealFields.length < 12)
                TextButton.icon(
                  onPressed: () =>
                      setState(() => mealFields.add(_MealFields())),
                  icon: const Icon(Icons.add),
                  label: const Text('Dodaj obrok s nutritivnim vrijednostima'),
                ),
            ],
            SwitchListTile(
              title: const Text('Premium'),
              value: premium,
              onChanged: (value) => setState(() => premium = value),
            ),
            SwitchListTile(
              title: const Text('Objavljeno'),
              value: published,
              onChanged: (value) => setState(() => published = value),
            ),
          ],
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
            (widget.nutrition ? 'durationDays' : 'durationMinutes'): int.parse(
              duration.text,
            ),
            'goalId': goal,
            'picture': ?picture,
            'removePicture': removePicture,
            'premium': premium,
            if (widget.nutrition) ...{
              'dietTypeId': type,
              'dailyCalories': int.parse(calories.text),
              'mealSchedule': meals.text.trim(),
              'meals': [for (final meal in mealFields) meal.toJson()],
            } else ...{
              'typeId': type,
              'difficulty': difficulty,
              'calories': int.tryParse(calories.text.trim()),
            },
            'published': published,
          });
        },
        child: const Text('Sačuvaj'),
      ),
    ],
  );
}
