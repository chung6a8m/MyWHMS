import { localText } from "@serenity-is/corelib";
import { formatExactDecimal } from "../Common/DecimalInput/ExactDecimal";

export function reportText(key: string) {
    return localText("Site.WarehouseReports." + key);
}

export function displayCount(value: number | bigint | string) {
    return formatExactDecimal(String(value));
}

export function displayMoney(value: string, currency: string, displayDecimals: number) {
    const match = /^(-?)(\d+)(?:\.(\d+))?$/.exec(value);
    if (!match) return value;
    const [, sign, integer, fraction = ""] = match;
    const retained = fraction.padEnd(displayDecimals, "0").slice(0, displayDecimals);
    const discarded = fraction.slice(displayDecimals);
    let magnitude = BigInt(integer + retained);
    // Match the product price display without passing the amount through Number.
    if (discarded[0] >= "5") magnitude++;
    const digits = String(magnitude).padStart(displayDecimals + 1, "0");
    const whole = displayDecimals ? digits.slice(0, -displayDecimals) : digits;
    const decimals = displayDecimals ? "." + digits.slice(-displayDecimals) : "";
    const invariant = (magnitude ? sign : "") + whole + decimals;
    return [formatExactDecimal(invariant), currency].filter(Boolean).join(" ");
}
