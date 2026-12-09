namespace MyWHMS.Attachments;

public sealed class WarehouseAttachmentOwnerLookupRequest : ServiceRequest
{
    public string? OwnerKind { get; set; }
    public string? ContainsText { get; set; }
    public int Skip { get; set; }
    public int Take { get; set; }
}

public sealed class WarehouseAttachmentOwnerRequest : ServiceRequest
{
    public string? OwnerKind { get; set; }
    public string? OwnerId { get; set; }
}

public sealed class WarehouseAttachmentIdRequest : ServiceRequest
{
    public string? Id { get; set; }
}

public sealed class WarehouseAttachmentOwnerList : ServiceResponse
{
    public WarehouseAttachmentOwner[] Owners { get; set; } = [];
    public bool HasMore { get; set; }
}

public sealed class WarehouseAttachmentOwner
{
    public string Id { get; set; } = "";
    public string Number { get; set; } = "";
}

public sealed class WarehouseAttachmentList : ServiceResponse
{
    public string OwnerNumber { get; set; } = "";
    public int[] WarehouseIds { get; set; } = [];
    public WarehouseAttachmentView[] Files { get; set; } = [];
}

public sealed class WarehouseAttachmentView : ServiceResponse
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string MediaType { get; set; } = "";
    public int Size { get; set; }
    public string UploadedUtc { get; set; } = "";
}

public sealed record WarehouseAttachmentDownload(string Name, string MediaType, byte[] Content);
