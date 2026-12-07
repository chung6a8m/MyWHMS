import { EditorUtils, EntityDialog } from "@serenity-is/corelib";
import { UserWarehouseGrantForm, UserWarehouseGrantRow, UserWarehouseGrantService } from "../../ServerTypes/WarehouseSecurity";

export class UserWarehouseGrantDialog extends EntityDialog<UserWarehouseGrantRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.WarehouseSecurity.");

    protected override getFormKey() { return UserWarehouseGrantForm.formKey; }
    protected override getRowDefinition() { return UserWarehouseGrantRow; }
    protected override getService() { return UserWarehouseGrantService.baseUrl; }

    protected form = new UserWarehouseGrantForm(this);

    protected override async deferredInit() {
        await super.deferredInit();
        this.form.AllWarehouses.change(() => this.updateWarehouseEditor());
    }

    protected override updateInterface() {
        super.updateInterface();
        this.updateWarehouseEditor();
    }

    protected override getSaveEntity(): UserWarehouseGrantRow {
        const entity = super.getSaveEntity();
        if (entity.AllWarehouses)
            entity.WarehouseId = null;
        return entity;
    }

    private updateWarehouseEditor() {
        const allWarehouses = this.form.AllWarehouses.value;
        if (allWarehouses)
            this.form.WarehouseId.value = "";
        EditorUtils.setReadOnly(this.form.WarehouseId, allWarehouses || this.readOnly);
        EditorUtils.setRequired(this.form.WarehouseId, !allWarehouses && !this.readOnly);
    }
}
