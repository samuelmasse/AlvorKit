namespace AlvorKit;

public static partial class FontSpriteBatchExtensions
{
    /// <summary>Measures multi-line and word-wrapped text in pixels without glyph snapping.</summary>
    public static Vec2 MeasureWrapped(this SpriteBatchWriter sprites, FontSize fontSize, string text, float maxWidth) =>
        MeasureWrapped(sprites, fontSize, (ReadOnlySpan<char>)text, maxWidth, 0f);

    /// <summary>Measures multi-line and word-wrapped text in pixels with optional glyph snapping.</summary>
    public static Vec2 MeasureWrapped(
        this SpriteBatchWriter sprites,
        FontSize fontSize,
        string text,
        float maxWidth,
        float snap) =>
        MeasureWrapped(sprites, fontSize, (ReadOnlySpan<char>)text, maxWidth, snap);

    /// <summary>Measures multi-line and word-wrapped character span in pixels without glyph snapping.</summary>
    public static Vec2 MeasureWrapped(
        this SpriteBatchWriter sprites,
        FontSize fontSize,
        ReadOnlySpan<char> text,
        float maxWidth) =>
        MeasureWrapped(sprites, fontSize, text, maxWidth, 0f);

    /// <summary>Measures multi-line and word-wrapped character span in pixels with optional glyph snapping.</summary>
    public static Vec2 MeasureWrapped(
        this SpriteBatchWriter sprites,
        FontSize fontSize,
        ReadOnlySpan<char> text,
        float maxWidth,
        float snap)
    {
        var maxLineWidth = 0f;
        var lines = 0;
        var splitter = new LineSplitter(sprites, fontSize, text, maxWidth, snap);

        while (splitter.MoveNext(out _, out var lineWidth))
        {
            if (lineWidth > maxLineWidth)
                maxLineWidth = lineWidth;

            lines++;
        }

        return new(maxLineWidth, lines * fontSize.Metrics.Height);
    }

    /// <summary>Draws wrapped multi-line text at unscaled size with left alignment.</summary>
    public static void WriteWrapped(
        this SpriteBatchWriter sprites,
        FontSize fontSize,
        string text,
        Vec2 position,
        float maxWidth,
        Vec4 color) =>
        WriteWrapped(sprites, fontSize, (ReadOnlySpan<char>)text, position, maxWidth, TextLineAlignment.Left, color, 1f, 0f);

    /// <summary>Draws wrapped multi-line text with explicit alignment, scale, and glyph snapping.</summary>
    public static void WriteWrapped(
        this SpriteBatchWriter sprites,
        FontSize fontSize,
        string text,
        Vec2 position,
        float maxWidth,
        TextLineAlignment alignment,
        Vec4 color,
        float scale,
        float snap) =>
        WriteWrapped(sprites, fontSize, (ReadOnlySpan<char>)text, position, maxWidth, alignment, color, scale, snap);

    /// <summary>Draws wrapped multi-line text where <paramref name="position"/> is the top-left of the text block in pixels.</summary>
    public static void WriteWrapped(
        this SpriteBatchWriter sprites,
        FontSize fontSize,
        ReadOnlySpan<char> text,
        Vec2 position,
        float maxWidth,
        TextLineAlignment alignment,
        Vec4 color,
        float scale,
        float snap)
    {
        var alignWidth = maxWidth > 0f ? maxWidth : MeasureWrapped(sprites, fontSize, text, maxWidth, snap).X;
        var lineHeight = fontSize.Metrics.Height;
        var lineIndex = 0;
        var splitter = new LineSplitter(sprites, fontSize, text, maxWidth, snap);

        while (splitter.MoveNext(out var line, out var lineWidth))
        {
            if (!line.IsEmpty)
            {
                var offsetX = alignment switch
                {
                    TextLineAlignment.Center => (alignWidth - lineWidth) * 0.5f,
                    TextLineAlignment.Right => alignWidth - lineWidth,
                    _ => 0f,
                };
                var linePos = new Vec2(position.X + offsetX, position.Y + (lineHeight * (lineIndex + 0.5f)));
                Write(sprites, fontSize, line, linePos, color, scale, snap);
            }

            lineIndex++;
        }
    }

    private ref struct LineSplitter(
        SpriteBatchWriter sprites,
        FontSize fontSize,
        ReadOnlySpan<char> text,
        float maxWidth,
        float snap)
    {
        private readonly SpriteBatchWriter sprites = sprites;
        private readonly FontSize fontSize = fontSize;
        private readonly ReadOnlySpan<char> text = text;
        private readonly float maxWidth = maxWidth;
        private readonly float snap = snap;
        private int index;
        private bool finished = text.IsEmpty;

        public bool MoveNext(out ReadOnlySpan<char> line, out float width)
        {
            if (finished)
            {
                line = [];
                width = 0f;
                return false;
            }

            var paragraphEnd = FindParagraphEnd(index);
            var paragraph = text[index..paragraphEnd];
            var nextParagraph = AdvancePastNewLine(paragraphEnd);

            if (paragraph.IsEmpty)
            {
                line = [];
                width = 0f;
                index = nextParagraph;
                finished = paragraphEnd >= text.Length;
                return true;
            }

            if (maxWidth <= 0f)
            {
                line = paragraph;
                width = Measure(sprites, fontSize, line, snap);
                index = nextParagraph;
                finished = paragraphEnd >= text.Length;
                return true;
            }

            var fullWidth = Measure(sprites, fontSize, paragraph, snap);

            if (fullWidth <= maxWidth)
            {
                line = paragraph;
                width = fullWidth;
                index = nextParagraph;
                finished = paragraphEnd >= text.Length;
                return true;
            }

            var fit = FindWrapSplit(paragraph, out var resumeOffset);
            line = paragraph[..fit].TrimEnd(' ');
            width = line.IsEmpty ? 0f : Measure(sprites, fontSize, line, snap);

            if (resumeOffset >= paragraph.Length)
            {
                index = nextParagraph;
                finished = paragraphEnd >= text.Length;
            }
            else
            {
                index += resumeOffset;
            }

            return true;
        }

        private readonly int FindParagraphEnd(int start)
        {
            var i = start;

            while (i < text.Length && text[i] != '\n' && text[i] != '\r')
                i++;

            return i;
        }

        private readonly int AdvancePastNewLine(int end)
        {
            if (end >= text.Length)
                return end;

            if (text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n')
                return end + 2;

            return end + 1;
        }

        private readonly int FindWrapSplit(ReadOnlySpan<char> paragraph, out int resumeOffset)
        {
            var bestWordEnd = 0;
            var pos = 0;

            while (pos < paragraph.Length)
            {
                while (pos < paragraph.Length && paragraph[pos] == ' ')
                    pos++;

                var wordEnd = pos;

                while (wordEnd < paragraph.Length && paragraph[wordEnd] != ' ')
                    wordEnd++;

                if (wordEnd == pos)
                    break;

                if (Measure(sprites, fontSize, paragraph[..wordEnd], snap) <= maxWidth)
                {
                    bestWordEnd = wordEnd;
                    pos = wordEnd;
                    continue;
                }

                break;
            }

            if (bestWordEnd > 0)
            {
                resumeOffset = bestWordEnd;

                while (resumeOffset < paragraph.Length && paragraph[resumeOffset] == ' ')
                    resumeOffset++;

                return bestWordEnd;
            }

            var charEnd = 1;

            while (charEnd < paragraph.Length && Measure(sprites, fontSize, paragraph[..(charEnd + 1)], snap) <= maxWidth)
                charEnd++;

            resumeOffset = charEnd;
            return charEnd;
        }
    }
}
