namespace Forma.Framework.Coordination.Blazor.WebView.Tests;

using System.ComponentModel;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using Xunit;

public sealed class ApplicationSwitchSequenceTests
{
    private static ApplicationSwitchSequence<string> CreateSequence(string held = "first")
        => new(() => held);

    private static void Switch(ApplicationSwitchSequence<string> sequence, string? followed, List<int>? numbers = null)
        => sequence.Accept<int>(number =>
        {
            numbers?.Add(number);

            return (number, followed);
        });

    public sealed class Accepting
    {
        [Fact]
        public void Should_number_each_switch_in_the_sequence_of_the_application_s_run()
        {
            // Arrange
            var sequence = CreateSequence();
            var numbers = new List<int>();

            // Act
            Switch(sequence, "second", numbers);
            Switch(sequence, null, numbers);
            Switch(sequence, "third", numbers);

            // Assert
            Assert.Multiple(
                () => Assert.Equal([1, 2, 3], numbers),
                () => Assert.StartsWith("application-", sequence.DocumentKey, StringComparison.Ordinal));
        }

        [Fact]
        public void Should_hand_back_what_the_switch_returns()
        {
            // Arrange
            var sequence = CreateSequence();

            // Act
            var result = sequence.Accept<string>(number => ($"switch {number}", null));

            // Assert
            Assert.Equal("switch 1", result);
        }
    }

    public sealed class Following
    {
        [Fact]
        public void Should_have_a_web_view_take_the_value_held_as_it_joins_and_follow_each_value_accepted_after_in_order()
        {
            // Arrange
            var sequence = CreateSequence("first");
            var follower = new RecordingFollower(sequence);

            // Act
            var started = follower.JoinAndFollow();
            Switch(sequence, "second");
            Switch(sequence, "third");

            // Assert
            Assert.Multiple(
                () => Assert.Equal("first", started),
                () => Assert.Equal(["first", "second", "third"], follower.Taken),
                () => Assert.Equal(["second", "third"], follower.Followed));
        }

        [Fact]
        public void Should_follow_nothing_where_a_switch_leaves_no_value()
        {
            // Arrange
            var sequence = CreateSequence();
            var follower = new RecordingFollower(sequence);
            follower.JoinAndFollow();

            // Act
            Switch(sequence, null);

            // Assert
            Assert.Empty(follower.Followed);
        }

        [Fact]
        public void Should_follow_only_the_latest_value_accepted_before_the_document_started_following()
        {
            // Arrange
            var sequence = CreateSequence();
            var follower = new RecordingFollower(sequence);
            follower.JoinOnly();

            // Act
            Switch(sequence, "second");
            Switch(sequence, "third");
            follower.Start();

            // Assert
            Assert.Equal(["third"], follower.Followed);
        }

        [Fact]
        public void Should_post_each_value_to_the_web_view_s_UI_thread()
        {
            // Arrange
            var sequence = CreateSequence();
            var context = new QueuedContext();
            var follower = new RecordingFollower(sequence);
            context.Run(() => follower.JoinAndFollow());

            // Act
            Switch(sequence, "second");
            var followedBeforeThread = follower.Followed.ToArray();
            context.RunQueued();

            // Assert
            Assert.Multiple(
                () => Assert.Empty(followedBeforeThread),
                () => Assert.Equal(["second"], follower.Followed));
        }
    }

    public sealed class Leaving
    {
        [Fact]
        public void Should_leave_out_a_web_view_whose_document_could_not_follow()
        {
            // Arrange
            var sequence = CreateSequence();
            var follower = new RecordingFollower(sequence) { CanFollow = false };
            follower.JoinAndFollow();

            // Act
            Switch(sequence, "second");
            Switch(sequence, "third");

            // Assert
            Assert.Equal(["second"], follower.Followed);
        }

        [Fact]
        public void Should_leave_out_a_web_view_whose_UI_thread_no_longer_takes_work()
        {
            // Arrange
            var sequence = CreateSequence();
            var context = new StoppingContext();
            var follower = new RecordingFollower(sequence);
            context.Run(() => follower.JoinAndFollow());

            // Act
            Switch(sequence, "second");
            context.IsStopped = false;
            Switch(sequence, "third");

            // Assert
            Assert.Multiple(
                () => Assert.True(follower.IsLeft),
                () => Assert.Empty(follower.Followed));
        }

        [Fact]
        public void Should_leave_out_a_web_view_whose_document_left_a_follow_unanswered_for_a_minute()
        {
            // Arrange
            var sequence = CreateSequence();
            var time = new FakeTimeProvider();
            var follower = new RecordingFollower(sequence, time) { IsAnswering = false };
            follower.JoinAndFollow();
            Switch(sequence, "second");

            // Act
            time.Advance(TimeSpan.FromSeconds(59));
            var isLeftBeforeMinute = follower.IsLeft;
            time.Advance(TimeSpan.FromSeconds(1));
            Switch(sequence, "third");

            // Assert
            Assert.Multiple(
                () => Assert.False(isLeftBeforeMinute),
                () => Assert.True(follower.IsLeft),
                () => Assert.Equal(["second"], follower.Followed));
        }

        [Fact]
        public void Should_leave_out_a_web_view_that_released_itself()
        {
            // Arrange
            var sequence = CreateSequence();
            var follower = new RecordingFollower(sequence);
            follower.JoinAndFollow();

            // Act
            follower.Leave();
            Switch(sequence, "second");

            // Assert
            Assert.Empty(follower.Followed);
        }
    }

    private sealed class RecordingFollower(ApplicationSwitchSequence<string> sequence, TimeProvider? timeProvider = null)
        : WebViewFollower<string>(sequence, timeProvider ?? TimeProvider.System, NullLogger.Instance)
    {
        public List<string> Taken { get; } = [];

        public List<string> Followed { get; } = [];

        public bool CanFollow { get; init; } = true;

        public bool IsAnswering { get; init; } = true;

        public bool IsLeft
            => IsReleased;

        public string JoinAndFollow()
        {
            var value = Join();
            StartFollowing();

            return value;
        }

        public string JoinOnly()
            => Join();

        public void Start()
            => StartFollowing();

        public void Leave()
            => Release();

        protected override void ApplyToThread(string value)
            => Taken.Add(value);

        // A document that doesn't answer gives up as the token does, which completes the follow inline, so the follower has left as the
        // clock's advance returns.
        protected override Task<bool> FollowDocumentAsync(string value, CancellationToken cancellationToken)
        {
            Followed.Add(value);

            if (IsAnswering)
            {
                return Task.FromResult(CanFollow);
            }

            var answer = new TaskCompletionSource<bool>();
            cancellationToken.Register(() => answer.TrySetResult(false));

            return answer.Task;
        }
    }

    // A UI thread that runs what's posted to it when the test drains it.
    private sealed class QueuedContext : SynchronizationContext
    {
        private readonly Queue<(SendOrPostCallback Callback, object? State)> _queue = new();

        public override void Post(SendOrPostCallback d, object? state)
            => _queue.Enqueue((d, state));

        public void Run(Action join)
        {
            var previous = Current;
            SetSynchronizationContext(this);

            try
            {
                join();
                RunQueued();
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }

        public void RunQueued()
        {
            while (_queue.TryDequeue(out var item))
            {
                item.Callback(item.State);
            }
        }
    }

    // A UI thread that refuses work once it's stopped, as a closed window's dispatcher does.
    private sealed class StoppingContext : SynchronizationContext
    {
        public bool IsStopped { get; set; }

        public override void Post(SendOrPostCallback d, object? state)
        {
            if (IsStopped)
            {
                throw new InvalidAsynchronousStateException("The thread no longer takes work.");
            }

            d(state);
        }

        public void Run(Action join)
        {
            var previous = Current;
            SetSynchronizationContext(this);

            try
            {
                join();
                IsStopped = true;
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }
    }
}
