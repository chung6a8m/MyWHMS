import { Authorization, EntityGrid } from "@serenity-is/corelib";
import { ExcelExportHelper } from "@serenity-is/extensions";

export abstract class ExcelExportGrid<TItem> extends EntityGrid<TItem> {
    protected getExcelExportPermission(): string | undefined { return undefined; }

    protected override getButtons() {
        const buttons = super.getButtons();
        const permission = this.getExcelExportPermission();
        if (!permission || Authorization.hasPermission(permission)) {
            buttons.push(ExcelExportHelper.createToolButton({
                grid: this,
                service: `${this.getService()}/ListExcel`
            }));
        }
        return buttons;
    }
}
