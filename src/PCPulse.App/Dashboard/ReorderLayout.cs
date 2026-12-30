namespace PCPulse.Dashboard;

/// <summary>
/// Where the items of a row or a column stand while one of them is dragged to another place.
/// Lengths and distances are along the list: widths in a row, heights in a column.
/// </summary>
public static class ReorderLayout
{
    /// <summary>
    /// The place the dragged item would take if it were let go now. It passes a neighbour when
    /// its leading edge is over that neighbour's middle, so half an item's length is enough.
    /// </summary>
    /// <param name="lengths">Each item's length, in the order they stand in.</param>
    /// <param name="spacing">The room between two items.</param>
    /// <param name="dragged">The place of the item that is dragged.</param>
    /// <param name="offset">How far it has been dragged from where it stood; negative towards the start.</param>
    public static int Target(IReadOnlyList<double> lengths, double spacing, int dragged, double offset)
    {
        if (dragged < 0 || dragged >= lengths.Count)
        {
            return dragged;
        }

        var start = 0.0;
        for (var i = 0; i < dragged; i++)
        {
            start += lengths[i] + spacing;
        }

        var leading = start + lengths[dragged] + offset;
        var trailing = start + offset;
        var target = dragged;
        var at = 0.0;
        for (var i = 0; i < lengths.Count; i++)
        {
            var middle = at + (lengths[i] / 2);
            if (i > dragged && middle < leading)
            {
                target++;
            }
            else if (i < dragged && middle > trailing)
            {
                target--;
            }

            at += lengths[i] + spacing;
        }

        return target;
    }

    /// <summary>
    /// How far each item stands from its own place once the dragged one has been given the
    /// place <paramref name="target"/>: the dragged one is over there, and the items it passed
    /// have each moved its length and one spacing the other way.
    /// </summary>
    public static double[] Shifts(IReadOnlyList<double> lengths, double spacing, int dragged, int target)
    {
        var shifts = new double[lengths.Count];
        if (dragged < 0 || dragged >= lengths.Count)
        {
            return shifts;
        }

        target = Math.Clamp(target, 0, lengths.Count - 1);
        var step = lengths[dragged] + spacing;
        for (var i = Math.Min(dragged, target); i <= Math.Max(dragged, target); i++)
        {
            if (i == dragged)
            {
                continue;
            }

            shifts[i] = target > dragged ? -step : step;
            shifts[dragged] += target > dragged ? lengths[i] + spacing : -(lengths[i] + spacing);
        }

        return shifts;
    }
}
