using System.Collections.Generic;
using UnityEngine;

public static class RectIntersectionFinder
{
    public static List<Point> GetIntersectionPoints(RectInt r1, RectInt r2)
    {
        List<Point> points = new List<Point>();

        CheckVerticalWithHorizontal(r1.xMin, r1.yMin, r1.yMax, r2.yMin, r2.xMin, r2.xMax, points);
        CheckVerticalWithHorizontal(r1.xMax, r1.yMin, r1.yMax, r2.yMin, r2.xMin, r2.xMax, points);
        CheckVerticalWithHorizontal(r1.xMin, r1.yMin, r1.yMax, r2.yMax, r2.xMin, r2.xMax, points);
        CheckVerticalWithHorizontal(r1.xMax, r1.yMin, r1.yMax, r2.yMax, r2.xMin, r2.xMax, points);

        CheckHorizontalWithVertical(r1.yMin, r1.xMin, r1.xMax, r2.xMin, r2.yMin, r2.yMax, points);
        CheckHorizontalWithVertical(r1.yMax, r1.xMin, r1.xMax, r2.xMin, r2.yMin, r2.yMax, points);
        CheckHorizontalWithVertical(r1.yMin, r1.xMin, r1.xMax, r2.xMax, r2.yMin, r2.yMax, points);
        CheckHorizontalWithVertical(r1.yMax, r1.xMin, r1.xMax, r2.xMax, r2.yMin, r2.yMax, points);

        return points;
    }

    private static void CheckVerticalWithHorizontal(int vertX, int vertYMin, int vertYMax, int horY, int horXMin, int horXMax, List<Point> points)
    {
        if (vertX >= horXMin && vertX <= horXMax && horY >= vertYMin && horY <= vertYMax)
        {
            Point candidate = new Point(vertX, horY);
            if (!points.Contains(candidate)) points.Add(candidate);
        }
    }

    private static void CheckHorizontalWithVertical(int horY, int horXMin, int horXMax, int vertX, int vertYMin, int vertYMax, List<Point> points)
    {
        if (horY >= vertYMin && horY <= vertYMax && vertX >= horXMin && vertX <= horXMax)
        {
            Point candidate = new Point(vertX, horY);
            if (!points.Contains(candidate)) points.Add(candidate);
        }
    }
}
