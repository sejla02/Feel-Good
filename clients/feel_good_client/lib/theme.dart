part of 'feel_good_client.dart';

const _violet = Color(0xff8724e8);
const _ink = Color(0xff182234);
const _muted = Color(0xff607085);
const _green = Color(0xff079971);
const _canvas = Color(0xfff5f6f8);
const _line = Color(0xffe5e8ee);

/// The look shared by the mobile and the desktop application.
ThemeData _feelGoodTheme() {
  final colors = ColorScheme.fromSeed(seedColor: _violet).copyWith(
    primary: _violet,
    onPrimary: Colors.white,
    primaryContainer: const Color(0xffeee0ff),
    onPrimaryContainer: const Color(0xff4b0d8a),
    secondaryContainer: const Color(0xffeee0ff),
    onSecondaryContainer: const Color(0xff4b0d8a),
    surface: Colors.white,
    onSurface: _ink,
    onSurfaceVariant: _muted,
    surfaceTint: Colors.transparent,
  );
  return ThemeData(
    colorScheme: colors,
    scaffoldBackgroundColor: _canvas,
    appBarTheme: const AppBarTheme(
      backgroundColor: _canvas,
      foregroundColor: _ink,
      scrolledUnderElevation: 0,
      centerTitle: false,
      titleTextStyle: TextStyle(
        color: _ink,
        fontSize: 22,
        fontWeight: FontWeight.bold,
      ),
    ),
    cardTheme: CardThemeData(
      color: Colors.white,
      elevation: 0,
      margin: const EdgeInsets.symmetric(vertical: 5),
      clipBehavior: Clip.antiAlias,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: const BorderSide(color: _line),
      ),
    ),
    dialogTheme: const DialogThemeData(backgroundColor: Colors.white),
    navigationBarTheme: const NavigationBarThemeData(
      backgroundColor: Colors.white,
      indicatorColor: Color(0xffeee0ff),
    ),
    snackBarTheme: const SnackBarThemeData(behavior: SnackBarBehavior.floating),
  );
}

InputDecoration _searchBox(String hint, {VoidCallback? onSearch}) =>
    InputDecoration(
      hintText: hint,
      filled: true,
      fillColor: Colors.white,
      isDense: true,
      counterText: '',
      border: const OutlineInputBorder(
        borderRadius: BorderRadius.all(Radius.circular(10)),
      ),
      enabledBorder: const OutlineInputBorder(
        borderRadius: BorderRadius.all(Radius.circular(10)),
        borderSide: BorderSide(color: Color(0xffc9cfda)),
      ),
      suffixIcon: IconButton(
        tooltip: 'Pretraži',
        icon: const Icon(Icons.search),
        onPressed: onSearch,
      ),
    );

/// Gives the fields of a full-page form an outline.
Widget _outlinedFields(BuildContext context, Widget child) => Theme(
  data: Theme.of(context).copyWith(
    inputDecorationTheme: const InputDecorationTheme(
      filled: true,
      fillColor: Colors.white,
      border: OutlineInputBorder(
        borderRadius: BorderRadius.all(Radius.circular(10)),
      ),
    ),
  ),
  child: child,
);

/// Dates as they are written here: 28. 12. 2026.
String _showDay(DateTime date) => '${date.day}. ${date.month}. ${date.year}.';

String _dayText(Object? day) => _showDay(DateTime.parse(day as String));

/// Numbers with a decimal comma.
String _number(Object? value) => _amount(value).replaceFirst('.', ',');

/// What to tell the user about a failed action.
String _problemText(Object problem) {
  if (problem is http.ClientException || problem is TimeoutException) {
    return 'Server nije dostupan. Provjerite da li je Feel Good API pokrenut.';
  }
  // Several requests were sent together. The first failure explains enough.
  if (problem is ParallelWaitError) {
    final first = switch (problem.errors) {
      (AsyncError? a, AsyncError? b) => a ?? b,
      (AsyncError? a, AsyncError? b, AsyncError? c) => a ?? b ?? c,
      _ => null,
    };
    if (first != null) return _problemText(first.error);
  }
  return problem.toString();
}

enum _Tone {
  waiting(Color(0xfffff0dc), Color(0xff8a4300)),
  good(Color(0xffdff5ed), Color(0xff05664b)),
  bad(Color(0xfffde8e7), Color(0xffa3211b)),
  done(Color(0xffe5effc), Color(0xff1d569f)),
  neutral(Color(0xffe9ecf1), Color(0xff4a586b));

  const _Tone(this.background, this.foreground);
  final Color background, foreground;
}

/// A short status in color. The text always says what the color means.
class _StatusBadge extends StatelessWidget {
  const _StatusBadge(this.label, this.tone);

  /// The API numbers booking statuses from 1.
  _StatusBadge.booking(int status)
    : this(
        _bookingStatuses[status - 1],
        const [
          _Tone.waiting,
          _Tone.good,
          _Tone.bad,
          _Tone.bad,
          _Tone.done,
        ][status - 1],
      );

  _StatusBadge.payment(int status)
    : this(
        _paymentStates[status - 1],
        const [_Tone.waiting, _Tone.good, _Tone.neutral, _Tone.done][status -
            1],
      );

  final String label;
  final _Tone tone;

  @override
  Widget build(BuildContext context) => DecoratedBox(
    decoration: BoxDecoration(
      color: tone.background,
      borderRadius: BorderRadius.circular(20),
    ),
    child: Padding(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      child: Text(
        label,
        style: TextStyle(
          color: tone.foreground,
          fontSize: 12,
          fontWeight: FontWeight.w600,
        ),
      ),
    ),
  );
}
