using System.IO;
using Microsoft.AspNetCore.Http;
using MyWHMS.Attachments;
using MyWHMS.Common;
using Serenity.Reporting;

namespace MyWHMS.Membership.Endpoints;

[Route("Services/Membership/PersonalProfile/[action]")]
[ConnectionKey("Default"), ServiceAuthorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalProfileEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    private const int MaximumRequestBytes = PersonalProfiles.MaxAvatarBytes + 64 * 1024;
    private readonly PersonalProfiles profiles = new(context);

    [HttpPost]
    public PersonalProfileDetails Retrieve(IUnitOfWork uow, ServiceRequest request) => profiles.Retrieve(uow);

    [HttpPost]
    public PersonalProfileDetails Update(IUnitOfWork uow, PersonalProfileUpdateRequest request) => profiles.Update(uow, request);

    [HttpPost]
    public FileContentResult Export(IUnitOfWork uow, ServiceRequest request, [FromServices] IExcelExporter exporter)
    {
        ReportColumn Column(string name, LocalText title) => new()
        {
            Name = name, Title = title.ToString(context.Localizer), DataType = typeof(string)
        };
        var bytes = exporter.Export(new[] { profiles.Retrieve(uow) },
        [
            Column(nameof(PersonalProfileDetails.FirstName), PersonalProfileTexts.FirstName),
            Column(nameof(PersonalProfileDetails.LastName), PersonalProfileTexts.LastName),
            Column(nameof(PersonalProfileDetails.CompanyLabel), PersonalProfileTexts.CompanyLabel)
        ]);
        return ExcelContentResult.Create(bytes, "Personal-Profile.xlsx");
    }

    [HttpGet]
    public ActionResult Avatar(IUnitOfWork uow)
    {
        var image = profiles.ReadAvatar(uow);
        if (image is null)
            return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(image.Content, image.MediaType);
    }

    [HttpPost, Consumes("multipart/form-data"), RequestSizeLimit(MaximumRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximumRequestBytes, ValueLengthLimit = 256, ValueCountLimit = 8)]
    [TransformIgnore]
    public async Task<ServiceResponse> UploadAvatar([FromForm] IFormFile? file, [FromServices] ISqlConnections connections,
        CancellationToken token)
    {
        if (file is null || Request.Form.Files.Count != 1 || file.Length <= 0 || file.Length > PersonalProfiles.MaxAvatarBytes)
            throw InvalidAvatar();
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".png" or ".jpg" or ".jpeg"))
            throw InvalidAvatar();
        var bytes = new byte[(int)file.Length];
        await using var stream = file.OpenReadStream();
        try
        {
            await stream.ReadExactlyAsync(bytes, token);
        }
        catch (EndOfStreamException)
        {
            throw InvalidAvatar();
        }
        if (AttachmentFileContent.GetMediaType(extension, bytes) is not { } mediaType)
            throw InvalidAvatar();

        token.ThrowIfCancellationRequested();
        using var connection = connections.NewByKey("Default");
        using var uow = BusinessUnitOfWork.Begin(connection);
        profiles.ReplaceAvatar(uow, bytes, mediaType);
        uow.Commit();
        return new();
    }

    private ValidationError InvalidAvatar() =>
        new("InvalidProfileAvatar", PersonalProfileTexts.InvalidAvatar.ToString(context.Localizer));
}
