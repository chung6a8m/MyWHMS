import { Culture, IStringValue, stringFormat, StringEditor, WidgetProps } from "@serenity-is/corelib";
import { ExactDecimalTexts } from "../../ServerTypes/Common/ExactDecimalTexts";
import { formatExactDecimal, parseExactDecimal } from "./ExactDecimal";

interface ExactDecimalEditorOptions {
    minimum: string;
    maximum: string;
    scale: number;
}

export class ExactDecimalEditor extends StringEditor<ExactDecimalEditorOptions> {
    static override [Symbol.typeInfo] = this.registerEditor("MyWHMS.Common.", [IStringValue]);

    constructor(props: WidgetProps<ExactDecimalEditorOptions>) {
        super(props);
        this.domNode.inputMode = "decimal";
        this.addValidationRule(input => {
            if (!input.value.trim() || this.value !== null)
                return null;

            const { minimum, maximum, scale } = this.options;
            return stringFormat(ExactDecimalTexts.LocalizedExactDecimal,
                formatExactDecimal(minimum), formatExactDecimal(maximum), scale, Culture.decimalSeparator);
        });
    }

    override get value(): string {
        const { minimum, maximum, scale } = this.options;
        return parseExactDecimal(this.domNode.value.trim(), scale, minimum, maximum);
    }

    override set value(value: string) {
        this.domNode.value = formatExactDecimal(value);
    }
}
