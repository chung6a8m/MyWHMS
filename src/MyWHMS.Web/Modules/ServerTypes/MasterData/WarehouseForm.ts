import { initFormType, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface WarehouseForm {
    Name: StringEditor;
    Description: StringEditor;
}

export class WarehouseForm extends PrefixedContext {
    static readonly formKey = 'MasterData.Warehouse';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!WarehouseForm.init) {
            WarehouseForm.init = true;

            initFormType(WarehouseForm, [
                'Name', StringEditor,
                'Description', StringEditor
            ]);
        }
    }
}