using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace ilcmp.Exports
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    internal class SGCodeExportPatch : Attribute
    {
        private readonly Type[] m_targets;

        internal Type[] Targets => m_targets;

        internal SGCodeExportPatch(params Type[] targets) => m_targets = targets;
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    internal class SGCodeIntrinsicMethod : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    internal class SGCodeReplacementMethod : Attribute
    {
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods)]
        private readonly Type m_base;
        private readonly string m_name;
        private readonly BindingFlags m_flag;
        private MethodInfo? m_cache;

        internal MethodInfo Method
        {
            get
            {
                if (m_cache == null)
                {
                    m_cache = m_base.GetMethod(m_name, m_flag) ?? 
                        throw new InvalidOperationException("Method does not exist from the information given.");
                }

                return m_cache;
            }
        }

        internal SGCodeReplacementMethod(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods)] Type functionType, 
            string functionName, 
            BindingFlags flags)
        {
            ArgumentNullException.ThrowIfNull(functionType, nameof(functionType));
            ArgumentException.ThrowIfNullOrEmpty(functionName, nameof(functionName)); 

            m_base = functionType;
            m_name = functionName;
            m_flag = flags;
        }
        
        internal SGCodeReplacementMethod(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods)]
            Type functionType, 
            string functionName) : this(functionType, functionName, BindingFlags.Default)
        {
        }
    }
}
