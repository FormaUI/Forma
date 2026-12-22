namespace Forma.Framework.Composer.Tests.Editing;

using Forma.Framework.Composer.Documents;
using Forma.Framework.Composer.Editing;

using Xunit;

public sealed class ComposerHistoryTests
{
    // The characters a history holds by default.
    private const int DefaultMaxCharacters = 8 * 1024 * 1024;

    private static ComposerDocument CreateDocument(string content)
        => new(ComposerDocumentFormat.Html, content);

    [Fact]
    public void Should_not_allow_undo_when_only_the_initial_state_is_recorded()
    {
        // Arrange
        var history = new ComposerHistory();

        // Act
        history.Record(CreateDocument("v1"));

        // Assert
        Assert.Multiple(
            () => Assert.False(history.CanUndo),
            () => Assert.False(history.CanRedo));
    }

    [Fact]
    public void Should_allow_undo_once_a_second_state_is_recorded()
    {
        // Arrange
        var history = new ComposerHistory();
        history.Record(CreateDocument("v1"));

        // Act
        history.Record(CreateDocument("v2"));

        // Assert
        Assert.True(history.CanUndo);
    }

    [Fact]
    public void Should_not_undo_when_nothing_was_recorded()
    {
        // Arrange
        var history = new ComposerHistory();

        // Act
        var undone = history.Undo();

        // Assert
        Assert.Null(undone);
    }

    [Fact]
    public void Should_return_the_preceding_state_on_undo()
    {
        // Arrange
        var history = new ComposerHistory();
        history.Record(CreateDocument("v1"));
        history.Record(CreateDocument("v2"));

        // Act
        var undone = history.Undo();

        // Assert
        Assert.Equal(CreateDocument("v1"), undone?.Document);
    }

    [Fact]
    public void Should_answer_the_selection_recorded_with_each_state_on_undo_and_redo()
    {
        // Arrange — the selection before the second state replaces the first state's, as an operation records it
        var history = new ComposerHistory();
        var typed = new ComposerSelection { Start = 2, End = 2 };
        var beforeOperation = new ComposerSelection { Start = 1, End = 2 };
        var afterOperation = new ComposerSelection { Start = 5, End = 5 };
        history.Record(CreateDocument("v1"), typed);
        history.Record(CreateDocument("v1"), beforeOperation);
        history.Record(CreateDocument("v2"), afterOperation);

        // Act
        var undone = history.Undo();
        var redone = history.Redo();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(new ComposerHistoryState(CreateDocument("v1"), beforeOperation), undone),
            () => Assert.Equal(new ComposerHistoryState(CreateDocument("v2"), afterOperation), redone));
    }

    [Fact]
    public void Should_step_back_one_state_per_undo()
    {
        // Arrange
        var history = new ComposerHistory();
        history.Record(CreateDocument("v1"));
        history.Record(CreateDocument("v2"));
        history.Record(CreateDocument("v3"));

        // Act
        var first = history.Undo();
        var second = history.Undo();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(CreateDocument("v2"), first?.Document),
            () => Assert.Equal(CreateDocument("v1"), second?.Document),
            () => Assert.False(history.CanUndo));
    }

    [Fact]
    public void Should_allow_redo_after_an_undo()
    {
        // Arrange
        var history = new ComposerHistory();
        history.Record(CreateDocument("v1"));
        history.Record(CreateDocument("v2"));

        // Act
        history.Undo();

        // Assert
        Assert.True(history.CanRedo);
    }

    [Fact]
    public void Should_not_redo_when_nothing_was_undone()
    {
        // Arrange
        var history = new ComposerHistory();
        history.Record(CreateDocument("v1"));

        // Act
        var redone = history.Redo();

        // Assert
        Assert.Null(redone);
    }

    [Fact]
    public void Should_return_the_state_it_was_undone_from_on_redo()
    {
        // Arrange
        var history = new ComposerHistory();
        history.Record(CreateDocument("v1"));
        history.Record(CreateDocument("v2"));
        history.Undo();

        // Act
        var redone = history.Redo();

        // Assert
        Assert.Equal(CreateDocument("v2"), redone?.Document);
    }

    [Fact]
    public void Should_clear_the_redo_stack_when_a_new_state_is_recorded()
    {
        // Arrange
        var history = new ComposerHistory();
        history.Record(CreateDocument("v1"));
        history.Record(CreateDocument("v2"));
        history.Undo();

        // Act
        history.Record(CreateDocument("v3"));

        // Assert
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void Should_clear_the_redo_stack_when_recording_a_state_matching_the_top_of_the_stack()
    {
        // Arrange
        var history = new ComposerHistory();
        history.Record(CreateDocument("v1"));
        history.Record(CreateDocument("v2"));
        history.Undo();

        // Act
        history.Record(CreateDocument("v1"));

        // Assert
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void Should_discard_the_oldest_state_beyond_capacity()
    {
        // Arrange
        var history = new ComposerHistory(maxCapacity: 2);
        history.Record(CreateDocument("v1"));
        history.Record(CreateDocument("v2"));
        history.Record(CreateDocument("v3"));

        // Act
        var undone = history.Undo();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(CreateDocument("v2"), undone?.Document),
            () => Assert.False(history.CanUndo));
    }

    [Fact]
    public void Should_discard_the_oldest_states_beyond_the_characters_it_holds()
    {
        // Arrange — three states, of which two fit in the characters a history holds by default
        var history = new ComposerHistory();
        var length = (DefaultMaxCharacters / 3) + 1;
        history.Record(CreateDocument(new string('a', length)));
        history.Record(CreateDocument(new string('b', length)));

        // Act
        history.Record(CreateDocument(new string('c', length)));
        var undone = history.Undo();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(CreateDocument(new string('b', length)), undone?.Document),
            () => Assert.False(history.CanUndo));
    }

    [Fact]
    public void Should_keep_the_state_the_document_holds_however_many_characters_it_holds()
    {
        // Arrange
        var history = new ComposerHistory();
        history.Record(CreateDocument("aaaa"));

        // Act
        history.Record(CreateDocument(new string('b', DefaultMaxCharacters + 1)));
        var isLongStateUndoable = history.CanUndo;
        history.Record(CreateDocument("cccc"));
        var undone = history.Undo();

        // Assert
        Assert.Multiple(
            () => Assert.False(isLongStateUndoable),
            () => Assert.Null(undone),
            () => Assert.False(history.CanUndo));
    }

    [Fact]
    public void Should_count_the_characters_of_states_undone_until_a_new_state_drops_them()
    {
        // Arrange — three states of a quarter of the characters each, two undone, then two new ones recorded in their place
        var history = new ComposerHistory();
        var length = DefaultMaxCharacters / 4;
        history.Record(CreateDocument(new string('a', length)));
        history.Record(CreateDocument(new string('b', length)));
        history.Record(CreateDocument(new string('c', length)));
        history.Undo();
        history.Undo();

        // Act
        history.Record(CreateDocument(new string('d', length)));
        history.Record(CreateDocument(new string('e', length)));
        var undone = history.Undo();
        var undoneAgain = history.Undo();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(CreateDocument(new string('d', length)), undone?.Document),
            () => Assert.Equal(CreateDocument(new string('a', length)), undoneAgain?.Document));
    }

    [Fact]
    public void Should_hold_the_characters_it_is_created_with()
    {
        // Arrange
        var history = new ComposerHistory(maxCharacters: 10);
        history.Record(CreateDocument("aaaa"));
        history.Record(CreateDocument("bbbb"));

        // Act
        history.Record(CreateDocument("cccc"));
        var undone = history.Undo();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(CreateDocument("bbbb"), undone?.Document),
            () => Assert.False(history.CanUndo),
            () => Assert.Equal(8 * 1024 * 1024, ComposerHistory.DefaultMaxCharacters));
    }

    [Fact]
    public void Should_reject_a_capacity_below_one()
    {
        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new ComposerHistory(0));
    }

    [Fact]
    public void Should_reject_a_character_capacity_below_one()
    {
        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new ComposerHistory(maxCharacters: 0));
    }

    [Fact]
    public void Should_clear_history()
    {
        // Arrange
        var history = new ComposerHistory();
        history.Record(CreateDocument("v1"));
        history.Record(CreateDocument("v2"));
        history.Undo();

        // Act
        history.Clear();

        // Assert
        Assert.Multiple(
            () => Assert.False(history.CanUndo),
            () => Assert.False(history.CanRedo));
    }
}
