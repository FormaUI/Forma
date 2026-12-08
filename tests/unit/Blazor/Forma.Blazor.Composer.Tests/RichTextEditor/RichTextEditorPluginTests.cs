namespace Forma.Blazor.Composer.Tests.RichTextEditor;

using Forma.Blazor.Components.Composer.RichTextEditor;
using Forma.Framework.Composer.Editing;

public sealed class RichTextEditorPluginTests
{
    public sealed class TryInsertAsync
    {
        private static readonly ResourceInsertion Resource = new() { Source = "/files/results.pdf", Name = "results.pdf", Kind = "file", Embed = false, Link = true };

        [Fact]
        public async Task Should_hand_a_resource_to_the_canvas_listening_and_answer_that_it_was_taken()
        {
            // Arrange
            var editor = new RichTextEditorPlugin();
            (string Command, object? Value)? requested = null;
            editor.CommandRequested += (command, value) => requested = (command, value);

            // Act
            var isInserted = await editor.TryInsertAsync(Resource, TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.True(isInserted),
                () => Assert.Equal(("insertResource", Resource), requested));
        }

        [Fact]
        public async Task Should_answer_that_a_resource_was_not_taken_while_no_canvas_listens()
        {
            // Arrange
            var editor = new RichTextEditorPlugin();

            // Act
            var isInserted = await editor.TryInsertAsync(Resource, TestContext.Current.CancellationToken);

            // Assert
            Assert.False(isInserted);
        }
    }
}
