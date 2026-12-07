import { FormatterBase } from "@serenity-is/corelib";
import { FormatterContext } from "@serenity-is/sleekgrid";
import { formatExactDecimal } from "./ExactDecimal";

export class ExactDecimalFormatter extends FormatterBase {
    static override [Symbol.typeInfo] = this.registerFormatter("MyWHMS.Common.");

    override format(ctx: FormatterContext): string {
        return ctx.escape(formatExactDecimal(ctx.value));
    }
}
