import { Authorization, EntityGrid, resolveServiceUrl } from "@serenity-is/corelib";
import { ExcelExportHelper } from "@serenity-is/extensions";
import { guardSessionNavigation, sessionBoundUrl } from "./Authentication/SessionManager";

export abstract class ExcelExportGrid<TItem> extends EntityGrid<TItem> {
    protected getExcelExportPermission(): string | undefined { return undefined; }

    protected override getButtons() {
        const buttons = super.getButtons();
        const permission = this.getExcelExportPermission();
        if (!permission || Authorization.hasPermission(permission)) {
            buttons.push(ExcelExportHelper.createToolButton({
                grid: this,
                service: sessionBoundUrl(resolveServiceUrl(`${this.getService()}/ListExcel`)),
                onViewSubmit: () => guardSessionNavigation() && this.prepareSubmit()
            }));
        }
        return buttons;
    }
}
