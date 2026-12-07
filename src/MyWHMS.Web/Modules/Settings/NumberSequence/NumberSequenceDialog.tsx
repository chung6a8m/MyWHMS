import { EntityDialog } from "@serenity-is/corelib";
import { NumberSequenceForm, NumberSequenceRow, NumberSequenceService } from "../../ServerTypes/Settings";

export class NumberSequenceDialog extends EntityDialog<NumberSequenceRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Settings.");

    protected override getFormKey() { return NumberSequenceForm.formKey; }
    protected override getRowDefinition() { return NumberSequenceRow; }
    protected override getService() { return NumberSequenceService.baseUrl; }

    protected form = new NumberSequenceForm(this);
}
