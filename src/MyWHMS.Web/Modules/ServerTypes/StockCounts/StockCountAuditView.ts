export interface StockCountAuditView {
    Revision?: string;
    Action?: string;
    ActorUserId?: number;
    ActorName?: string;
    OccurredAtUtc?: string;
    OperationId?: string;
    BusinessDate?: string;
    ReversalReason?: string;
}