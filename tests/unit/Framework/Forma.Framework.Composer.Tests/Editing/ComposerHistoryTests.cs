namespace Forma.Framework.Composer.Tests.Editing;

using Forma.Framework.Composer.Documents;
using Forma.Framework.Composer.Editing;
using Forma.Framework.Resources;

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
    public void Should_answer_the_state_below_with_the_selection_the_undone_change_began_at_and_keep_its_own_for_a_redo()
    {
        // Arrange — "hello" typed at 0, then "XY" typed at 2, each state recording where its typing ended and where it began
        var history = new ComposerHistory();
        var helloEnded = new ComposerSelection { Start = 5, End = 5 };
        var typedEnded = new ComposerSelection { Start = 4, End = 4 };
        var typedBegan = new ComposerSelection { Start = 2, End = 2 };
        history.Record(CreateDocument(string.Empty));
        history.Record(CreateDocument("hello"), helloEnded, previousSelection: new ComposerSelection { Start = 0, End = 0 });
        history.Record(CreateDocument("heXYllo"), typedEnded, typedBegan);

        // Act
        var undone = history.Undo();
        history.Undo();
        var redone = history.Redo();

        // Assert — the undo puts the caret where "XY" began, and the redo back to "hello" where "hello" ended
        Assert.Multiple(
            () => Assert.Equal((CreateDocument("hello"), typedBegan), (undone?.Document, undone?.Selection)),
            () => Assert.Equal((CreateDocument("hello"), helloEnded), (redone?.Document, redone?.Selection)));
    }

    [Fact]
    public void Should_answer_the_state_below_with_its_own_selection_where_the_undone_change_recorded_none_it_began_at()
    {
        // Arrange
        var history = new ComposerHistory();
        var recorded = new ComposerSelection { Start = 3, End = 3 };
        history.Record(CreateDocument("v1"), recorded);
        history.Record(CreateDocument("v2"), new ComposerSelection { Start = 4, End = 4 });

        // Act
        var undone = history.Undo();

        // Assert
        Assert.Equal(new ComposerHistoryState(CreateDocument("v1"), recorded), undone);
    }

    [Fact]
    public void Should_replace_the_top_state_s_selection_for_its_own_document_and_keep_the_selection_its_change_began_at()
    {
        // Arrange — a second record of the top state's document, as a command that knows the selection it left makes, naming no start
        var history = new ComposerHistory();
        var began = new ComposerSelection { Start = 1, End = 1 };
        var left = new ComposerSelection { Start = 6, End = 6 };
        history.Record(CreateDocument("v1"));
        history.Record(CreateDocument("v2"), new ComposerSelection { Start = 2, End = 2 }, began);

        // Act
        history.Record(CreateDocument("v2"), left);
        var undone = history.Undo();
        var redone = history.Redo();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(began, undone?.Selection),
            () => Assert.Equal(new ComposerHistoryState(CreateDocument("v2"), left) { PreviousSelection = began }, redone));
    }

    [Fact]
    public void Should_replace_the_top_state_for_a_copy_of_its_document_holding_its_attachments_in_a_list_of_its_own()
    {
        // Arrange — the top state's document carries an attachment, and a copy of it, its attachments in a list of its own, is recorded
        var history = new ComposerHistory();
        var document = CreateDocument("v2") with { Attachments = [new ResourceInfo("/files/brief.pdf")] };
        var copy = document with { Attachments = [.. document.Attachments] };
        var left = new ComposerSelection { Start = 2, End = 2 };
        history.Record(CreateDocument("v1"));
        history.Record(document, new ComposerSelection { Start = 1, End = 1 });

        // Act
        history.Record(copy, left);
        var undone = history.Undo();
        var redone = history.Redo();

        // Assert — the copy took the top state's place, so one undo goes back to the state below
        Assert.Multiple(
            () => Assert.Equal("v1", undone?.Document.Content),
            () => Assert.False(history.CanRedo),
            () => Assert.Equal((copy, left), (redone?.Document, redone?.Selection)));
    }

    [Fact]
    public void Should_take_the_selection_a_record_of_the_top_state_s_document_names_its_change_began_at()
    {
        // Arrange — an editor committed an insertion naming no start, and the composer records the selection it went over
        var history = new ComposerHistory();
        var insertedOver = new ComposerSelection { Start = 1, End = 3 };
        history.Record(CreateDocument("v1"));
        history.Record(CreateDocument("v2"), new ComposerSelection { Start = 5, End = 5 });

        // Act
        history.Record(CreateDocument("v2"), new ComposerSelection { Start = 5, End = 5 }, insertedOver);
        var undone = history.Undo();

        // Assert
        Assert.Equal(insertedOver, undone?.Selection);
    }

    [Fact]
    public void Should_record_a_state_with_its_selection_alone_through_a_history_that_keeps_no_previous_selection()
    {
        // Arrange — a host's own history implementing the record of a selection alone
        IComposerHistory history = new SelectionOnlyHistory();

        // Act
        history.Record(CreateDocument("v1"), new ComposerSelection { Start = 2, End = 2 }, new ComposerSelection { Start = 0, End = 0 });

        // Assert
        Assert.Equal([new ComposerHistoryState(CreateDocument("v1"), new ComposerSelection { Start = 2, End = 2 })], ((SelectionOnlyHistory)history).Recorded);
    }

    // A history of a host's own, written before a record carried the selection its change began at.
    private sealed class SelectionOnlyHistory : IComposerHistory
    {
        public List<ComposerHistoryState> Recorded { get; } = [];

        public bool CanUndo
            => false;

        public bool CanRedo
            => false;

        public void Record(ComposerDocument document, ComposerSelection? selection = null)
            => Recorded.Add(new ComposerHistoryState(document, selection));

        public ComposerHistoryState? Undo()
            => null;

        public ComposerHistoryState? Redo()
            => null;

        public void Clear()
            => Recorded.Clear();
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
