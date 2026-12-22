namespace Forma.Blazor.Composer.Tests.RichTextEditor;

using Forma.Blazor.Components.Composer.RichTextEditor;
using Forma.Framework.Composer.Editing;

public sealed class RichTextEditorPluginTests
{
    public sealed class TryInsertAsync
    {
        private static readonly ResourceInsertion Resource = new() { Source = "/files/results.pdf", Name = "results.pdf", Kind = "file", Embed = false, Link = true };

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Should_hand_an_insertion_to_the_canvas_joined_and_answer_whether_the_canvas_put_it_in(bool isPutIn)
        {
            // Arrange
            var editor = new RichTextEditorPlugin();
            List<ComposerInsertion> handed = [];
            using var registration = editor.JoinInsertions(resource =>
            {
                handed.Add(resource);

                return Task.FromResult(isPutIn);
            });

            // Act
            var isInserted = await editor.TryInsertAsync(Resource, TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(isPutIn, isInserted),
                () => Assert.Equal([Resource], handed));
        }

        [Fact]
        public async Task Should_answer_once_the_canvas_has_put_the_resource_in()
        {
            // Arrange
            var editor = new RichTextEditorPlugin();
            var putIn = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = editor.JoinInsertions(_ => putIn.Task);

            // Act
            var insertion = editor.TryInsertAsync(Resource, TestContext.Current.CancellationToken).AsTask();
            var wasAnsweredEarly = insertion.IsCompleted;
            putIn.SetResult(true);
            var isInserted = await insertion;

            // Assert
            Assert.Multiple(
                () => Assert.False(wasAnsweredEarly),
                () => Assert.True(isInserted));
        }

        [Fact]
        public async Task Should_answer_that_a_resource_was_not_taken_while_no_canvas_is_joined()
        {
            // Arrange
            var editor = new RichTextEditorPlugin();

            // Act
            var isInserted = await editor.TryInsertAsync(Resource, TestContext.Current.CancellationToken);

            // Assert
            Assert.False(isInserted);
        }

        [Fact]
        public async Task Should_answer_that_a_resource_was_not_taken_once_the_canvas_has_left()
        {
            // Arrange
            var editor = new RichTextEditorPlugin();
            var registration = editor.JoinInsertions(_ => Task.FromResult(true));
            registration.Dispose();

            // Act
            var isInserted = await editor.TryInsertAsync(Resource, TestContext.Current.CancellationToken);

            // Assert
            Assert.False(isInserted);
        }

        [Fact]
        public async Task Should_keep_the_canvas_that_joined_last_when_one_before_it_leaves()
        {
            // Arrange
            var editor = new RichTextEditorPlugin();
            var leaving = editor.JoinInsertions(_ => Task.FromResult(false));
            using var joined = editor.JoinInsertions(_ => Task.FromResult(true));

            // Act
            leaving.Dispose();
            var isInserted = await editor.TryInsertAsync(Resource, TestContext.Current.CancellationToken);

            // Assert
            Assert.True(isInserted);
        }
    }
}
