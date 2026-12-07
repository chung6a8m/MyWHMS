import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface UnitMeasureRow {
    Id?: number;
    Name?: string;
    Description?: string;
}

export abstract class UnitMeasureRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.UnitMeasure';
    static readonly lookupKey = 'MasterData.UnitMeasure';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<UnitMeasureRow>('MasterData.UnitMeasure') }
    static async getLookupAsync() { return getLookupAsync<UnitMeasureRow>('MasterData.UnitMeasure') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<UnitMeasureRow>();
}