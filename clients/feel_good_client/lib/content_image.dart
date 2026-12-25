part of 'feel_good_client.dart';

/// Lets the user pick a picture and shrinks it to fit the 2 MB server limit.
/// Returns null when nothing was chosen.
Future<Uint8List?> _pickPicture(int longest) async {
  final file = await openFile(
    acceptedTypeGroups: const [
      XTypeGroup(
        label: 'Slike',
        extensions: ['jpg', 'jpeg', 'png'],
        mimeTypes: ['image/jpeg', 'image/png'],
        uniformTypeIdentifiers: ['public.jpeg', 'public.png'],
      ),
    ],
  );
  if (file == null) return null;
  try {
    return await _shrinkPicture(await file.readAsBytes(), longest);
  } catch (_) {
    throw const ApiException(
      'Sliku nije moguće otvoriti. Odaberite JPG ili PNG.',
    );
  }
}

Future<Uint8List> _shrinkPicture(Uint8List source, int limit) async {
  final codec = await ui.instantiateImageCodecWithSize(
    await ui.ImmutableBuffer.fromUint8List(source),
    getTargetSize: (width, height) {
      final longest = width > height ? width : height;
      if (longest <= limit) return ui.TargetImageSize(width: width);
      return width >= height
          ? ui.TargetImageSize(width: limit)
          : ui.TargetImageSize(height: limit);
    },
  );
  try {
    final image = (await codec.getNextFrame()).image;
    try {
      final data = await image.toByteData(format: ui.ImageByteFormat.png);
      return data!.buffer.asUint8List();
    } finally {
      image.dispose();
    }
  } finally {
    codec.dispose();
  }
}

String _contentImagePath(bool nutrition, int id) =>
    '/api/content-images/${nutrition ? 'Nutrition' : 'Workout'}/$id';

/// The picture of a workout or nutrition plan, or an icon when it has none.
class _ContentImage extends StatelessWidget {
  const _ContentImage({
    required this.api,
    required this.nutrition,
    required this.id,
    required this.version,
    this.width = 64,
    this.height = 48,
    this.radius = 8,
  });

  final Api api;
  final bool nutrition;
  final int? id;

  /// When the picture was last changed. Null when there is none.
  final String? version;
  final double width, height, radius;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final placeholder = ColoredBox(
      color: scheme.surfaceContainerHighest,
      child: Center(
        child: Icon(
          nutrition ? Icons.restaurant_menu : Icons.fitness_center,
          color: scheme.onSurfaceVariant,
        ),
      ),
    );
    return ClipRRect(
      borderRadius: BorderRadius.circular(radius),
      child: SizedBox(
        width: width,
        height: height,
        child: id == null || version == null
            ? placeholder
            : FutureBuilder<Uint8List>(
                future: api.picture(
                  _contentImagePath(nutrition, id!),
                  version!,
                ),
                builder: (_, result) => result.hasData
                    ? Image.memory(
                        result.data!,
                        fit: BoxFit.cover,
                        excludeFromSemantics: true,
                        gaplessPlayback: true,
                        errorBuilder: (_, _, _) => placeholder,
                      )
                    : placeholder,
              ),
      ),
    );
  }
}
