using NUnit.Framework;

namespace Renga.Core.Tests
{
    public class AssemblySmokeTests
    {
        [Test]
        public void EditModeTestRunsInCoreTestAssembly()
        {
            Assert.That(typeof(AssemblySmokeTests).Assembly.GetName().Name, Is.EqualTo("Renga.Core.Tests"));
        }
    }
}
