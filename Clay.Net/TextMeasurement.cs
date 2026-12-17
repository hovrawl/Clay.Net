// Ported from Clay (https://github.com/nicbarker/clay), (c) 2024 Nic Barker, zlib licence.
// This is an altered C# version of clay.h, not the original. See PORTING.md for the source map.

using System;
using System.Collections.Generic;
using Clay.Net.Internal;

namespace Clay.Net;

// Text measurement and word cache: clay.h lines 1594-1778 (Clay__HashStringContentsWithConfig,
// Clay__AddMeasuredWord, Clay__MeasureTextCached). The cache is keyed by the text contents and font
// settings instead of a 32-bit hash, so there are no collisions (PORTING.md D3).
public sealed partial class ClayContext
{
    private static readonly string SpaceChar = " "; // clay.h: CLAY__SPACECHAR
    private readonly List<MeasureTextCacheKey> staleKeys = [];

    // clay.h: Clay__MeasureTextCached
    private MeasureTextCacheItem MeasureTextCached(string text, in TextElementConfig config)
    {
        if (measureText is null)
        {
            if (!textMeasurementFunctionNotSetWarned)
            {
                textMeasurementFunctionNotSetWarned = true;
                Error(ErrorType.TextMeasurementFunctionNotProvided, "Clay's internal MeasureText function is null. You may have forgotten to call Clay_SetMeasureTextFunction(), or passed a NULL function pointer by mistake.");
            }
            return defaultMeasureTextCacheItem;
        }

        MeasureTextCacheKey key = new(text, config.FontId, config.FontSize, config.LetterSpacing);
        if (measureTextCache.TryGetValue(key, out MeasureTextCacheItem? cached))
        {
            cached.Generation = generation;
            return cached;
        }

        MeasureTextCacheItem measured = new() { Generation = generation };
        List<MeasuredWord> words = new(8);
        int start = 0;
        int end = 0;
        float lineWidth = 0;
        float measuredWidth = 0;
        float measuredHeight = 0;
        float spaceWidth = measureText(new TextSlice(SpaceChar, 0, 1), config, measureTextUserData).Width;
        while (end < text.Length)
        {
            char current = text[end];
            if (current == ' ' || current == '\n')
            {
                int length = end - start;
                Dimensions dimensions = default;
                if (length > 0)
                {
                    dimensions = measureText(new TextSlice(text, start, length), config, measureTextUserData);
                }
                measured.MinWidth = Max(dimensions.Width, measured.MinWidth);
                measuredHeight = Max(measuredHeight, dimensions.Height);
                if (current == ' ')
                {
                    dimensions.Width += spaceWidth;
                    words.Add(new MeasuredWord { StartOffset = start, Length = length + 1, Width = dimensions.Width });
                    lineWidth += dimensions.Width;
                }
                if (current == '\n')
                {
                    if (length > 0)
                    {
                        words.Add(new MeasuredWord { StartOffset = start, Length = length, Width = dimensions.Width });
                    }
                    words.Add(new MeasuredWord { StartOffset = end + 1, Length = 0, Width = 0 });
                    lineWidth += dimensions.Width;
                    measuredWidth = Max(lineWidth, measuredWidth);
                    measured.ContainsNewlines = true;
                    lineWidth = 0;
                }
                start = end + 1;
            }
            end++;
        }
        if (end - start > 0)
        {
            Dimensions dimensions = measureText(new TextSlice(text, start, end - start), config, measureTextUserData);
            words.Add(new MeasuredWord { StartOffset = start, Length = end - start, Width = dimensions.Width });
            lineWidth += dimensions.Width;
            measuredHeight = Max(measuredHeight, dimensions.Height);
            measured.MinWidth = Max(dimensions.Width, measured.MinWidth);
        }
        measuredWidth = Max(lineWidth, measuredWidth) - config.LetterSpacing;
        measured.Words = words.ToArray();
        measured.WordCount = words.Count;
        measured.UnwrappedDimensions = new Dimensions(measuredWidth, measuredHeight);
        measureTextCache[key] = measured;
        return measured;
    }

    // Upstream evicts entries unseen for more than two frames while walking a hash bucket; the port sweeps periodically.
    private void PruneMeasureTextCache()
    {
        staleKeys.Clear();
        foreach (KeyValuePair<MeasureTextCacheKey, MeasureTextCacheItem> entry in measureTextCache)
        {
            if (generation - entry.Value.Generation > 2)
            {
                staleKeys.Add(entry.Key);
            }
        }
        foreach (MeasureTextCacheKey key in staleKeys)
        {
            measureTextCache.Remove(key);
        }
    }

    // clay.h: "Wrap text" block of Clay__CalculateFinalLayout (lines 2583-2637)
    private void WrapText(ElementList textElements)
    {
        for (int textElementIndex = 0; textElementIndex < textElements.Count; ++textElementIndex)
        {
            LayoutElement containerElement = textElements[textElementIndex];
            containerElement.WrappedLinesStart = wrappedTextLines.Count;
            containerElement.WrappedLinesLength = 0;
            MeasureTextCacheItem measureTextCacheItem = MeasureTextCached(containerElement.Text, containerElement.TextConfig);
            float lineWidth = 0;
            float lineHeight = containerElement.TextConfig.LineHeight > 0 ? containerElement.TextConfig.LineHeight : containerElement.PreferredDimensions.Height;
            int lineLengthChars = 0;
            int lineStartOffset = 0;
            string text = containerElement.Text;
            if (!measureTextCacheItem.ContainsNewlines && containerElement.PreferredDimensions.Width <= containerElement.Dimensions.Width)
            {
                wrappedTextLines.Add(new WrappedTextLine { Dimensions = containerElement.Dimensions, Start = 0, Length = text.Length });
                containerElement.WrappedLinesLength++;
                continue;
            }
            float spaceWidth = measureText!(new TextSlice(SpaceChar, 0, 1), containerElement.TextConfig, measureTextUserData).Width;
            int wordIndex = 0;
            while (wordIndex < measureTextCacheItem.WordCount)
            {
                MeasuredWord measuredWord = measureTextCacheItem.Words[wordIndex];
                // Only word on the line is too large, just render it anyway
                if (lineLengthChars == 0 && lineWidth + measuredWord.Width > containerElement.Dimensions.Width)
                {
                    wrappedTextLines.Add(new WrappedTextLine { Dimensions = new Dimensions(measuredWord.Width, lineHeight), Start = measuredWord.StartOffset, Length = measuredWord.Length });
                    containerElement.WrappedLinesLength++;
                    wordIndex++;
                    lineStartOffset = measuredWord.StartOffset + measuredWord.Length;
                }
                // measuredWord.Length == 0 means a newline character
                else if (measuredWord.Length == 0 || lineWidth + measuredWord.Width > containerElement.Dimensions.Width)
                {
                    bool finalCharIsSpace = text.Length > 0 && text[Math.Max(lineStartOffset + lineLengthChars - 1, 0)] == ' ';
                    wrappedTextLines.Add(new WrappedTextLine
                    {
                        Dimensions = new Dimensions(lineWidth + (finalCharIsSpace ? -spaceWidth : 0), lineHeight),
                        Start = lineStartOffset,
                        Length = lineLengthChars + (finalCharIsSpace ? -1 : 0),
                    });
                    containerElement.WrappedLinesLength++;
                    if (lineLengthChars == 0 || measuredWord.Length == 0)
                    {
                        wordIndex++;
                    }
                    lineWidth = 0;
                    lineLengthChars = 0;
                    lineStartOffset = measuredWord.StartOffset;
                }
                else
                {
                    lineWidth += measuredWord.Width + containerElement.TextConfig.LetterSpacing;
                    lineLengthChars += measuredWord.Length;
                    wordIndex++;
                }
            }
            if (lineLengthChars > 0)
            {
                wrappedTextLines.Add(new WrappedTextLine
                {
                    Dimensions = new Dimensions(lineWidth - containerElement.TextConfig.LetterSpacing, lineHeight),
                    Start = lineStartOffset,
                    Length = lineLengthChars,
                });
                containerElement.WrappedLinesLength++;
            }
            containerElement.Dimensions.Height = lineHeight * containerElement.WrappedLinesLength;
        }
    }
}
