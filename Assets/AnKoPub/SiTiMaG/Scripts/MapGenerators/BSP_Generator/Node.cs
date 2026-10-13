using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

public class Node
{
    private int MinLeafSize = BSPGenerator.MinLeafSize;
    private int MinHallWidth = BSPGenerator.MinHallsWidth;
    private int MaxHallWidth = BSPGenerator.MaxHallsWidth;
    public bool RandomizeHallWidth = BSPGenerator.RandomHallWidth;

    Point Position;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public Node LeftChild { get; private set; }
    public Node RightChild { get; private set; }
    public RectInt Room { get; private set; }
    public List<RectInt> Halls { get; private set; }

    public Node(Point startPoint, int width, int height)
    {
        Position = startPoint;
        Width = width;
        Height = height;
    }

    public bool Split()
    {
        if (LeftChild != null || RightChild != null) return false;

        bool splitH = Random.Range(0f, 1f) > 0.5;

        if (Width > Height && Width / Height >= 1.25) splitH = false;
        else if (Height > Width && Height / Width >= 1.25) splitH = true;

        var max = (splitH ? Height : Width) - MinLeafSize;
        if (max <= MinLeafSize) return false;
        var split = Random.Range(MinLeafSize, max);

        if (splitH)
        {
            LeftChild = new Node(Position, Width, split);
            RightChild = new Node(new Point(Position.X, Position.Y + split), Width, Height - split);
        }
        else
        {
            LeftChild = new Node(Position, split, Height);
            RightChild = new Node(new Point(Position.X + split, Position.Y), Width - split, Height);
        }
        return true;
    }

    public void CreateRooms()
    {
        if (LeftChild != null || RightChild != null)
        {
            if (LeftChild != null) LeftChild.CreateRooms();

            if (RightChild != null) RightChild.CreateRooms();

            if (LeftChild != null && RightChild != null)
                CreateHall(LeftChild.GetRoom(), RightChild.GetRoom());
        }

        else
        {
            Point roomSize;
            Point roomPos;

            roomSize = new Point(Random.Range(3, Width - 2), Random.Range(3, Height - 2));
            roomPos = new Point(Random.Range(1, Width - roomSize.X - 1), Random.Range(1, Height - roomSize.Y - 1));
            Room = new RectInt(Position.X + roomPos.X, Position.Y + roomPos.Y, roomSize.X, roomSize.Y);
        }
    }

    public RectInt GetRoom()
    {
        if (Room != RectInt.zero) return Room;
        else
        {
            var lRoom = RectInt.zero;
            var rRoom = RectInt.zero;

            if (LeftChild != null)
                lRoom = LeftChild.GetRoom();
            if (RightChild != null)
                rRoom = RightChild.GetRoom();
            if (lRoom == RectInt.zero && rRoom == RectInt.zero) return RectInt.zero;
            else if (rRoom == RectInt.zero) return lRoom;
            else if (lRoom == RectInt.zero) return rRoom;
            else if (Random.Range(0f, 1f) > 0.5) return lRoom;
            else return rRoom;
        }
    }

    public void CreateHall(RectInt l, RectInt r)
    {
        Halls = new List<RectInt>();

        var point1 = new Point(Random.Range(l.xMin + 2, l.xMax - 2), Random.Range(l.yMin + 2, l.yMax - 2));
        var point2 = new Point(Random.Range(r.xMin + 2, r.xMax - 2), Random.Range(r.yMin + 2, r.yMax - 2));

        var w = point2.X - point1.X;
        var h = point2.Y - point1.Y;

        if (w < 0)
        {
            if (h < 0)
            {
                if (Random.Range(0f, 1f) < 0.5)
                {
                    Halls.Add(new RectInt(point2.X, point1.Y, Mathf.Abs(w) + MaxHallWidth, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth));
                    Halls.Add(new RectInt(point2.X, point2.Y, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth, Mathf.Abs(h)));
                }
                else
                {
                    Halls.Add(new RectInt(point2.X, point2.Y, Mathf.Abs(w) + MaxHallWidth, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth));
                    Halls.Add(new RectInt(point1.X, point2.Y, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth, Mathf.Abs(h)));
                }
            }

            else if (h > 0)
            {
                if (Random.Range(0f, 1f) < 0.5)
                {
                    Halls.Add(new RectInt(point2.X, point1.Y, Mathf.Abs(w) + MaxHallWidth, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth));
                    Halls.Add(new RectInt(point2.X, point1.Y, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth, Mathf.Abs(h)));
                }
                else
                {
                    Halls.Add(new RectInt(point2.X, point2.Y, Mathf.Abs(w) + MaxHallWidth, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth));
                    Halls.Add(new RectInt(point1.X, point1.Y, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth, Mathf.Abs(h)));
                }
            }
            else Halls.Add(new RectInt(point2.X, point2.Y, Mathf.Abs(w), RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth));

        }

        else if (w > 0)
        {
            if (h < 0)
            {
                if (Random.Range(0f, 1f) < 0.5)
                {
                    Halls.Add(new RectInt(point1.X, point2.Y, Mathf.Abs(w) + MaxHallWidth, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth));
                    Halls.Add(new RectInt(point1.X, point2.Y, RandomizeHallWidth ? Random.Range(0, MaxHallWidth) : MaxHallWidth, Mathf.Abs(h)));
                }
                else
                {
                    Halls.Add(new RectInt(point1.X, point1.Y, Mathf.Abs(w) + MaxHallWidth, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth));
                    Halls.Add(new RectInt(point2.X, point2.Y, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth, Mathf.Abs(h)));
                }
            }

            else if (h > 0)
            {
                if (Random.Range(0f, 1f) < 0.5)
                {
                    Halls.Add(new RectInt(point1.X, point1.Y, Mathf.Abs(w) + MaxHallWidth, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth));
                    Halls.Add(new RectInt(point2.X, point1.Y, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth, Mathf.Abs(h)));
                }
                else
                {
                    Halls.Add(new RectInt(point1.X, point2.Y, Mathf.Abs(w) + MaxHallWidth, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth));
                    Halls.Add(new RectInt(point1.X, point1.Y, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth, Mathf.Abs(h)));
                }
            }
            else Halls.Add(new RectInt(point1.X, point1.Y, Mathf.Abs(w), RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth));
        }
        else
        {
            if (h < 0) Halls.Add(new RectInt(point2.X, point2.Y, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth, Mathf.Abs(h)));
            else if (h > 0) Halls.Add(new RectInt(point1.X, point1.Y, RandomizeHallWidth ? Random.Range(MinHallWidth, MaxHallWidth) : MaxHallWidth, Mathf.Abs(h)));
        }
    }
}