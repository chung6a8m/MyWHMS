import { fieldsProxy } from "@serenity-is/corelib";

export interface NumberSequenceRow {
    Id?: number;
    SequenceKey?: string;
    Prefix?: string;
    LastValue?: number;
}

export abstract class NumberSequenceRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'SequenceKey';
    static readonly localTextPrefix = 'Settings.NumberSequence';
    static readonly deletePermission = 'DENY';
    static readonly insertPermission = 'DENY';
    static readonly readPermission = 'Settings:Read';
    static readonly updatePermission = 'DENY';

    static readonly Fields = fieldsProxy<NumberSequenceRow>();
}