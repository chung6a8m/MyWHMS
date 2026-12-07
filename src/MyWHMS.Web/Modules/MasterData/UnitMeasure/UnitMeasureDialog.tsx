import { EntityDialog } from "@serenity-is/corelib";
import { UnitMeasureForm, UnitMeasureRow, UnitMeasureService } from "../../ServerTypes/MasterData";

export class UnitMeasureDialog extends EntityDialog<UnitMeasureRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return UnitMeasureForm.formKey; }
    protected override getRowDefinition() { return UnitMeasureRow; }
    protected override getService() { return UnitMeasureService.baseUrl; }

    protected form = new UnitMeasureForm(this);
}
