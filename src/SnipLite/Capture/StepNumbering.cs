namespace SnipLite;

/// <summary>Per-document cursor. A draft never consumes a number, even when cancelled mid-drag.</summary>
internal sealed class StepNumbering
{
    internal const int Min = 1, Max = 999;
    private int _next = Min;
    internal int Next
    {
        get => _next;
        set => _next = Math.Clamp(value, Min, Max);
    }

    internal void Preview(StepShape step) => step.Number = step.Numbered ? Next : 0;

    private void Assign(StepShape step)
    {
        Preview(step);
        if (step.Numbered) Next++;
    }

    internal void Add(List<Shape> shapes, Shape shape)
    {
        if (shape is StepShape step) Assign(step);
        shapes.Add(shape);
    }

    // Only reclaim the end of a run. Deleting an earlier step must not renumber its neighbours.
    private void Release(List<Shape> shapes, StepShape step)
    {
        if (step.Numbered && Next == step.Number + 1 &&
            shapes.LastOrDefault(s => s is StepShape { Numbered: true }) == step)
            Next = step.Number;
    }

    internal void Remove(List<Shape> shapes, Shape shape)
    {
        if (shape is StepShape step) Release(shapes, step);
        shapes.Remove(shape);
    }

    internal void Restyle(List<Shape> shapes, StepShape step, AnnotationBar bar)
    {
        var numbered = step.Numbered;
        if (bar.StepSequence == StepSequence.None) Release(shapes, step);
        step.ApplyStyle(bar);
        if (step.Numbered != numbered) Assign(step);
    }
}
