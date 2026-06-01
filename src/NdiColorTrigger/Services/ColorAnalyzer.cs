using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using NdiColorTrigger.Models;

namespace NdiColorTrigger.Services;

public sealed class ColorAnalyzer
{
    public event Action<AnalysisResult>? AnalysisComplete;

    private readonly IReadOnlyList<PaletteColor> _palette;
    private readonly int _targetWidth;
    private readonly int _targetHeight;
    private readonly double _minDominanceThreshold;
    private readonly double _minFallbackThreshold;

    public ColorAnalyzer(
        IReadOnlyList<PaletteColor> palette,
        int[] downscale,
        double minDominanceThreshold,
        double minFallbackThreshold = 0.15)
    {
        _palette = palette;
        _targetWidth = downscale[0];
        _targetHeight = downscale[1];
        _minDominanceThreshold = minDominanceThreshold;
        _minFallbackThreshold = minFallbackThreshold;
    }

    public Task AnalyzeAsync(byte[] bgraPixels, int srcWidth, int srcHeight, int srcStride, long timecode)
    {
        return Task.Run(() =>
        {
            var result = Analyze(bgraPixels, srcWidth, srcHeight, srcStride, timecode);
            AnalysisComplete?.Invoke(result);
        });
    }

    private AnalysisResult Analyze(byte[] bgraPixels, int srcWidth, int srcHeight, int srcStride, long timecode)
    {
        int paletteSize = _palette.Count;
        var votes = new int[paletteSize];

        using var image = Image.LoadPixelData<Bgra32>(bgraPixels, srcWidth, srcHeight);
        image.Mutate(ctx => ctx.Resize(_targetWidth, _targetHeight, KnownResamplers.Box));

        image.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < row.Length; x++)
                {
                    ref var px = ref row[x];
                    
                    // Cek piksel terhadap filter RGB Bounding Box masing-masing warna
                    for (int i = 0; i < paletteSize; i++)
                    {
                        var c = _palette[i];
                        if (px.R >= c.RMin && px.R <= c.RMax &&
                            px.G >= c.GMin && px.G <= c.GMax &&
                            px.B >= c.BMin && px.B <= c.BMax)
                        {
                            // Jika masuk rentang, berikan vote dan berhenti mengecek warna lain
                            votes[i]++;
                            break; 
                        }
                    }
                    // Jika tidak ada yang cocok (misal: Hitam, Abu-abu, Putih), piksel otomatis Golput.
                }
            }
        });

        int totalPixels = _targetWidth * _targetHeight;
        int maxVotes = 0, dominantIdx = 0;
        
        for (int i = 0; i < paletteSize; i++)
        {
            if (votes[i] > maxVotes)
            {
                maxVotes = votes[i];
                dominantIdx = i;
            }
        }

        double dominanceRatio = (double)maxVotes / totalPixels;

        var voteRatios = new double[paletteSize];
        for (int i = 0; i < paletteSize; i++)
            voteRatios[i] = (double)votes[i] / totalPixels;

        bool isIdle = dominanceRatio < _minDominanceThreshold;

        // Low-light fallback: scene is dark but one color leads with >minFallbackThreshold → still declare it dominant
        if (isIdle && dominanceRatio > _minFallbackThreshold)
            isIdle = false;

        return new AnalysisResult
        {
            Timecode       = timecode,
            DominantColor  = isIdle ? null : _palette[dominantIdx],
            DominanceRatio = isIdle ? 0.0 : dominanceRatio,
            VoteRatios     = voteRatios,
        };
    }
}