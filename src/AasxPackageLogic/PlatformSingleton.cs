using System;
using System.Collections.Generic;
using System.Text;

namespace AasxPackageLogic
{
    /// <summary>
    /// Holds services specific to the platform (WPF, Blazor, MAUI..)
    /// Note: Main applications shall set platform specific functions.
    /// </summary>
    public static class PlatformSingleton
    {
        private static PlatformServices instance = null;
        private static readonly object padlock = new object();

        /// <summary>
        /// The Singleton for Options
        /// </summary>
        public static PlatformServices Curr
        {
            get
            {
                lock (padlock)
                {
                    if (instance == null)
                    {
                        instance = new PlatformServices();
                    }
                    return instance;
                }
            }
        }

        public class PlatformServices
        {
            /// <summary>
            /// Combines a file name together with a platform specfic path to the
            /// default place where options are being stored.
            /// </summary>
            public Func<string, string> CompleteOptionsFN = null;
        }

    }
}
