import { Culture } from "@serenity-is/corelib";

export function formatExactDecimal(value: string): string {
    if (!value)
        return "";

    const [integer, fraction] = value.split(".");
    const grouped = integer.replace(/\B(?=(\d{3})+(?!\d))/g, () => Culture.groupSeparator);
    return fraction === undefined ? grouped : grouped + Culture.decimalSeparator + fraction;
}

export function parseExactDecimal(input: string, scale: number, minimum: string, maximum: string): string | null {
    const [whole, fraction = "", ...extra] = input.split(Culture.decimalSeparator);
    if (extra.length || (input.includes(Culture.decimalSeparator) && !/^\d+$/.test(fraction)) ||
        fraction.length > scale)
        return null;

    const groups = whole.split(Culture.groupSeparator);
    if (groups.length > 1 &&
        (!/^\d{1,3}$/.test(groups[0]) || groups.slice(1).some(group => !/^\d{3}$/.test(group))))
        return null;

    const digits = groups.join("");
    if (!/^\d*$/.test(digits) || (!digits && !fraction))
        return null;

    const integer = digits.replace(/^0+/, "") || "0";
    if (integer.length > maximum.split(".")[0].length)
        return null;

    const magnitude = BigInt(integer + fraction.padEnd(scale, "0"));
    if (magnitude < scaledInteger(minimum, scale) || magnitude > scaledInteger(maximum, scale))
        return null;

    return fraction ? integer + "." + fraction : integer;
}

function scaledInteger(value: string, scale: number): bigint {
    const [integer, fraction = ""] = value.split(".");
    return BigInt(integer + fraction.padEnd(scale, "0"));
}
