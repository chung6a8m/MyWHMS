using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Attachments.Endpoints;

[Route("Services/Attachments/WarehouseAttachment/[action]")]
[ConnectionKey("Default"), ServiceAuthorize(WarehousePermissionKeys.View)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WarehouseAttachmentEndpoint(IRequestContext context, IConfiguration configuration,
    ILogger<WarehouseAttachmentEndpoint> logger) : BusinessServiceEndpoint
{
    private const int MaximumRequestBytes = WarehouseAttachments.MaxFileBytes + 64 * 1024;
    private readonly WarehouseAttachments attachments = new(context);

    [HttpPost]
    public WarehouseAttachmentOwnerList Owners(IUnitOfWork uow, WarehouseAttachmentOwnerLookupRequest request) =>
        attachments.Owners(uow, request);

    [HttpPost]
    public WarehouseAttachmentList List(IUnitOfWork uow, WarehouseAttachmentOwnerRequest request) => attachments.List(uow, request);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Update, Override = false)]
    [Consumes("multipart/form-data"), RequestSizeLimit(MaximumRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximumRequestBytes, ValueLengthLimit = 256, ValueCountLimit = 8)]
    [TransformIgnore]
    public async Task<WarehouseAttachmentView> Upload(IUnitOfWork uow, [FromForm] WarehouseAttachmentUploadForm form,
        CancellationToken cancellationToken)
    {
        var file = form?.File;
        if (file is null || Request.Form.Files.Count != 1 || file.Length <= 0 || file.Length > WarehouseAttachments.MaxFileBytes)
            throw InvalidUpload();

        var content = new byte[(int)file.Length];
        await using var stream = file.OpenReadStream();
        try
        {
            await stream.ReadExactlyAsync(content, cancellationToken);
        }
        catch (EndOfStreamException)
        {
            throw InvalidUpload();
        }

        return await attachments.UploadAsync(uow, form!.OwnerKind, form.OwnerId, file.FileName, content,
            configuration, logger, cancellationToken);
    }

    [HttpGet]
    public ActionResult Download(IUnitOfWork uow, [FromQuery] string? id)
    {
        try
        {
            var file = attachments.Download(uow, id);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(file.Content, file.MediaType, file.Name);
        }
        catch (ValidationError error) when (error.ErrorCode == "AttachmentUnavailable")
        {
            return NotFound();
        }
    }

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Delete, Override = false)]
    public ServiceResponse Remove(IUnitOfWork uow, WarehouseAttachmentIdRequest request)
    {
        attachments.Remove(uow, request.Id);
        return new();
    }

    private ValidationError InvalidUpload() => new("InvalidAttachment", AttachmentUiTexts.InvalidUpload.ToString(context.Localizer));
}

[TransformIgnore]
public sealed class WarehouseAttachmentUploadForm
{
    public string? OwnerKind { get; set; }
    public string? OwnerId { get; set; }
    public IFormFile? File { get; set; }
}
