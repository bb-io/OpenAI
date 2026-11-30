using Apps.OpenAI.DataSourceHandlers;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Dictionaries;
using Blackbird.Applications.Sdk.Common.Dynamic;

namespace Apps.OpenAI.Models.Requests.Image;

public class ImageRequest
{
    public string Prompt { get; set; }
    
    [Display("Output image name", Description = "The name of the output image without the extension.")]
    public string? OutputImageName { get; set; }
        
    [StaticDataSource(typeof(ImageSizeDataSourceHandler))]
    public string? Size { get; set; }

    [Display("Quality", Description = "Rendering quality supported by all current GPT Image models.")]
    [StaticDataSource(typeof(QualityDataSourceHandler))]
    public string? Quality { get; set; }
    
    [Display("Style (legacy)", Description = "Legacy DALL-E setting. Ignored by GPT Image models.")]
    [StaticDataSource(typeof(StyleDataSourceHandler))]
    public string? Style { get; set; }
}