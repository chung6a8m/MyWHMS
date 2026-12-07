import { BooleanEditor, initFormType, LookupEditor, PrefixedContext } from "@serenity-is/corelib";

export interface UserWarehouseGrantForm {
    UserId: LookupEditor;
    AllWarehouses: BooleanEditor;
    WarehouseId: LookupEditor;
}

export class UserWarehouseGrantForm extends PrefixedContext {
    static readonly formKey = 'WarehouseSecurity.UserWarehouseGrant';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!UserWarehouseGrantForm.init) {
            UserWarehouseGrantForm.init = true;

            initFormType(UserWarehouseGrantForm, [
                'UserId', LookupEditor,
                'AllWarehouses', BooleanEditor,
                'WarehouseId', LookupEditor
            ]);
        }
    }
}