# Moving weighted average costing

Positive stock average is inventory value divided by base quantity for each warehouse/product. A receipt adds acquisition value. An issue uses the average at its position in the serialized posting order. A full issue removes the exact remaining amount. The ledger records signed quantity and value, descriptive unit cost and the prior basis. Independent SQL reconciles ledger deltas and value-only adjustments to the projection. [Owner decisions](../decisions/OWNER_DECISIONS.md#whms-02c-valuation-dates-and-precision-approved-2026-12-07)

For a negative adjustment that crosses zero, value the deficit quantity using the positive balance's exact ratio immediately before depletion. Keep that last positive basis for later negative issues. A missing basis rejects the issue, and a zero-valued positive receipt can establish a zero-priced basis. Each deficit stores its original and remaining quantity and value. Receipts cover oldest lots first and write linked value-only adjustments for `provisional value covered − incoming value allocated`. A receipt that crosses into positive stock carries the exact remaining incoming value into its positive quantity.

For example, receive 10 at 10,000, then issue 15 at the current average. The balance becomes −5 with value −50,000. Receiving 5 at 14,000 records +70,000 acquisition value and −20,000 settlement, leaving zero quantity and zero value.

Linked returns consume at most the originating line's quantity and proportionate recorded value. The final return takes the remaining original value. A return that would leave negative value against positive stock or an unexplained residual at zero fails. Transfer conservation is required with the transfer workflow in WHMS-04A. Post reversal is qualified in WHMS-02D.

The migration preserves quantity-only history from WHMS-02A and WHMS-02B with unknown valuation. A nonzero pre-existing unvalued balance must receive an approved opening valuation before costed posting. An empty unvalued balance can take its first valued receipt while the old rows retain unknown value. The first costed receipt requires an explicit acquisition price, including zero when applicable.

The commercial receipt entry contract distinguishes source-UOM price, authoritative acquisition amount and descriptive base-unit cost. Use the authoritative amount for valuation and exact compensation. Allocation of rounding across receipts on the same PO line remains subject to Q-12. [Purchase receipt entry contract](PURCHASE_RECEIPT_ENTRY.md)
