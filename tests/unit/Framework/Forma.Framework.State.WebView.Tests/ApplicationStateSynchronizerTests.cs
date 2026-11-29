namespace Forma.Framework.State.WebView.Tests;

using System.ComponentModel;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using Xunit;

public sealed class ApplicationStateSynchronizerTests
{
    private static ApplicationStateSynchronizer<string> CreateSynchronizer(string held = "first")
        => new(() => held);

    private static void Switch(ApplicationStateSynchronizer<string> synchronizer, string? followed, List<int>? numbers = null)
        => synchronizer.Accept<int>(number =>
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
            var synchronizer = CreateSynchronizer();
            var numbers = new List<int>();

            // Act
            Switch(synchronizer, "second", numbers);
            Switch(synchronizer, null, numbers);
            Switch(synchronizer, "third", numbers);

            // Assert
            Assert.Multiple(
                () => Assert.Equal([1, 2, 3], numbers),
                () => Assert.StartsWith("application-", synchronizer.SequenceKey, StringComparison.Ordinal));
        }

        [Fact]
        public void Should_hand_back_what_the_switch_returns()
        {
            // Arrange
            var synchronizer = CreateSynchronizer();

            // Act
            var result = synchronizer.Accept<string>(number => ($"switch {number}", null));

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
            var synchronizer = CreateSynchronizer("first");
            var follower = new RecordingFollower(synchronizer);

            // Act
            var started = follower.JoinAndFollow();
            Switch(synchronizer, "second");
            Switch(synchronizer, "third");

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
            var synchronizer = CreateSynchronizer();
            var follower = new RecordingFollower(synchronizer);
            follower.JoinAndFollow();

            // Act
            Switch(synchronizer, null);

            // Assert
            Assert.Empty(follower.Followed);
        }

        [Fact]
        public void Should_follow_only_the_latest_value_accepted_before_the_document_started_following()
        {
            // Arrange
            var synchronizer = CreateSynchronizer();
            var follower = new RecordingFollower(synchronizer);
            follower.JoinOnly();

            // Act
            Switch(synchronizer, "second");
            Switch(synchronizer, "third");
            follower.Start();

            // Assert
            Assert.Equal(["third"], follower.Followed);
        }

        [Fact]
        public void Should_post_each_value_to_the_web_view_s_UI_thread()
        {
            // Arrange
            var synchronizer = CreateSynchronizer();
            var context = new QueuedContext();
            var follower = new RecordingFollower(synchronizer);
            context.Run(() => follower.JoinAndFollow());

            // Act
            Switch(synchronizer, "second");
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
            var synchronizer = CreateSynchronizer();
            var follower = new RecordingFollower(synchronizer) { CanFollow = false };
            follower.JoinAndFollow();

            // Act
            Switch(synchronizer, "second");
            Switch(synchronizer, "third");

            // Assert
            Assert.Equal(["second"], follower.Followed);
        }

        [Fact]
        public void Should_leave_out_a_web_view_whose_UI_thread_no_longer_takes_work()
        {
            // Arrange
            var synchronizer = CreateSynchronizer();
            var context = new StoppingContext();
            var follower = new RecordingFollower(synchronizer);
            context.Run(() => follower.JoinAndFollow());

            // Act
            Switch(synchronizer, "second");
            context.IsStopped = false;
            Switch(synchronizer, "third");

            // Assert
            Assert.Multiple(
                () => Assert.True(follower.IsLeft),
                () => Assert.Empty(follower.Followed));
        }

        [Fact]
        public void Should_leave_out_a_web_view_whose_document_left_a_follow_unanswered_for_a_minute()
        {
            // Arrange
            var synchronizer = CreateSynchronizer();
            var time = new FakeTimeProvider();
            var follower = new RecordingFollower(synchronizer, time) { IsAnswering = false };
            follower.JoinAndFollow();
            Switch(synchronizer, "second");

            // Act
            time.Advance(TimeSpan.FromSeconds(59));
            var isLeftBeforeMinute = follower.IsLeft;
            time.Advance(TimeSpan.FromSeconds(1));
            Switch(synchronizer, "third");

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
            var synchronizer = CreateSynchronizer();
            var follower = new RecordingFollower(synchronizer);
            follower.JoinAndFollow();

            // Act
            follower.Leave();
            Switch(synchronizer, "second");

            // Assert
            Assert.Empty(follower.Followed);
        }
    }

    private sealed class RecordingFollower(ApplicationStateSynchronizer<string> synchronizer, TimeProvider? timeProvider = null)
        : WebViewStateFollower<string>(synchronizer, timeProvider ?? TimeProvider.System, NullLogger.Instance)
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
