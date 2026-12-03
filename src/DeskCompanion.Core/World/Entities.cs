using DeskCompanion.Core.Sprites;

namespace DeskCompanion.Core.World;

public enum PropKind { Treat, Ball, Bed, Box, Heart, Sleep, Poof, Post, Carton, Bubble, Note, Laser, Star, Chute }

/// <summary>A thing that is not a companion: toy, food, furniture, bubble, or particle. (X, Y) is the middle of its bottom edge.</summary>
public sealed class Prop(int id, PropKind kind, double x, double y)
{
    public int Id { get; } = id;
    public PropKind Kind { get; } = kind;
    public double X { get; set; } = x;
    public double Y { get; set; } = y;
    public double VX { get; set; }
    public double VY { get; set; }
    public bool Resting { get; set; }
    public bool Held { get; set; }
    public bool Hidden { get; set; }
    public double Age { get; set; }
    /// <summary>Seconds until it goes away; infinite for things the user removes.</summary>
    public double Lifetime { get; set; } = double.PositiveInfinity;
    public double Roll { get; set; }
    public int Bites { get; set; }
    public long SupportWindow { get; set; }
    public bool Gone { get; set; }
    /// <summary>Drawing size in percent.</summary>
    public int Percent { get; init; } = 100;
    /// <summary>Bubbles and notes stay above the head of this companion; a bed belongs to it.</summary>
    public Companion? Owner { get; set; }
    /// <summary>The companion that is eating, carrying, or using it.</summary>
    public Companion? User { get; set; }
    /// <summary>Bubble picture, or note text.</summary>
    public string Text { get; init; } = "";
    /// <summary>World time of the last throw by the user.</summary>
    public double Thrown { get; set; } = double.NegativeInfinity;
    // Pointer movement while held, for throwing.
    internal double DragX, DragY, DragTime;

    public bool HasPhysics => Kind is PropKind.Treat or PropKind.Ball or PropKind.Bed or PropKind.Post or PropKind.Carton;
    public bool Draggable => HasPhysics;
    public bool Clickable => Draggable || Kind == PropKind.Note;
    /// <summary>Furniture stays until the user removes it.</summary>
    public bool IsFurniture => Kind is PropKind.Bed or PropKind.Post or PropKind.Carton;
    public bool InUseBy(Companion c) => User is { } u && u != c && u.Present && u.UsingProp == this;
}

/// <summary>One picture to show. Left and Top are desktop coordinates.</summary>
public readonly record struct SpriteView(int Id, PixelImage Image, int Left, int Top, bool Interactive);
