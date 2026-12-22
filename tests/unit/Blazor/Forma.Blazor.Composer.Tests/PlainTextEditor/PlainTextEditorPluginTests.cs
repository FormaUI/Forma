namespace Forma.Blazor.Composer.Tests.PlainTextEditor;

using Forma.Blazor.Components.Composer.PlainTextEditor;
using Forma.Framework.Composer.Editing;

public sealed class PlainTextEditorPluginTests
{
    public sealed class TryInsertAsync
    {
        private static readonly TextInsertion Text = new() { Text = "Results" };

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Should_hand_an_insertion_to_the_editor_joined_and_answer_whether_the_editor_put_it_in(bool isPutIn)
        {
            // Arrange
            var editor = new PlainTextEditorPlugin();
            List<ComposerInsertion> handed = [];
            using var registration = editor.JoinInsertions(insertion =>
            {
                handed.Add(insertion);

                return Task.FromResult(isPutIn);
            });

            // Act
            var isInserted = await editor.TryInsertAsync(Text, TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(isPutIn, isInserted),
                () => Assert.Equal([Text], handed));
        }

        [Fact]
        public async Task Should_answer_that_an_insertion_was_not_taken_while_no_editor_is_joined()
        {
            // Arrange
            var editor = new PlainTextEditorPlugin();

            // Act
            var isInserted = await editor.TryInsertAsync(Text, TestContext.Current.CancellationToken);

            // Assert
            Assert.False(isInserted);
        }

        [Fact]
        public async Task Should_answer_that_an_insertion_was_not_taken_once_the_editor_has_left()
        {
            // Arrange
            var editor = new PlainTextEditorPlugin();
            var registration = editor.JoinInsertions(_ => Task.FromResult(true));
            registration.Dispose();

            // Act
            var isInserted = await editor.TryInsertAsync(Text, TestContext.Current.CancellationToken);

            // Assert
            Assert.False(isInserted);
        }
    }
}
