using System;
using KlangHub.Classes;
using Xunit;

namespace KlangHub.Tests.Application
{
    public class SingleInstanceTests
    {
        private static string AnUnusedName() => @"Local\KlangHub-test-" + Guid.NewGuid().ToString("N");

        [Fact]
        public void The_first_copy_gets_it_and_the_second_does_not()
        {
            var name = AnUnusedName();

            using var first = SingleInstance.TryAcquire(name);
            Assert.True(first.IsOnlyInstance);

            using var second = SingleInstance.TryAcquire(name);
            Assert.False(second.IsOnlyInstance);
        }

        [Fact]
        public void The_next_copy_may_start_once_the_first_has_gone()
        {
            var name = AnUnusedName();

            using (var first = SingleInstance.TryAcquire(name))
                Assert.True(first.IsOnlyInstance);

            using var next = SingleInstance.TryAcquire(name);
            Assert.True(next.IsOnlyInstance);
        }

        [Fact]
        public void Two_people_signed_in_at_once_each_get_their_own()
        {
            Assert.StartsWith(@"Local\", SingleInstance.Name);
        }

        [Fact]
        public void The_name_says_nothing_about_who_is_running_it()
        {
            Assert.Equal(@"Local\KlangHub-c0ffee42-9b1e-4f7a-8a53-3d2c6b5e10a4", SingleInstance.Name);
        }
    }
}
