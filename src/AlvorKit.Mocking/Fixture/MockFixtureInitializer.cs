namespace AlvorKit;

/// <summary>
/// Scans a test fixture instance for <see cref="MockAttribute"/>, <see cref="PartialMockAttribute"/>,
/// <see cref="ProvideAttribute"/>, and <see cref="SutAttribute"/> members and wires them together.
/// </summary>
internal static class MockFixtureInitializer
{
    /// <summary>Initializes all annotated members on <paramref name="target"/> and returns the fixture.</summary>
    internal static MockFixture Initialize(object target, MockBehavior defaultUndeclaredBehavior)
    {
        ArgumentNullException.ThrowIfNull(target);
        var fixture = new MockFixture(defaultUndeclaredBehavior);
        var slots = CollectMembers(target.GetType());
        var sutSlots = new List<(MemberSlot Slot, SutAttribute Attribute)>();

        for (int index = 0; index < slots.Count; index++)
        {
            MemberSlot slot = slots[index];
            MockAttribute? mockAttr = slot.GetCustomAttribute<MockAttribute>();
            PartialMockAttribute? partialAttr = slot.GetCustomAttribute<PartialMockAttribute>();
            ProvideAttribute? provideAttr = slot.GetCustomAttribute<ProvideAttribute>();
            SutAttribute? sutAttr = slot.GetCustomAttribute<SutAttribute>();

            ValidateSingleRole(slot, mockAttr != null, partialAttr != null, provideAttr != null, sutAttr != null);

            if (mockAttr != null)
            {
                object mock = Mock.Create(slot.MemberType, mockAttr.Behavior);
                slot.SetValue(target, mock);
                fixture.RegisterDeclared(slot.MemberType, slot.Name, mock);
            }
            else if (partialAttr != null)
            {
                object existing = slot.GetValue(target) ?? throw new MockException(
                    $"[PartialMock] member '{slot.Name}' on '{target.GetType().Name}' must be initialized " +
                    "to a real instance before Mock.Init runs.");

                object partial = Mock.PartialObject(existing);

                if (!ReferenceEquals(partial, existing))
                    slot.SetValue(target, partial);

                fixture.RegisterDeclared(slot.MemberType, slot.Name, partial);
            }
            else if (provideAttr != null)
            {
                object? provided = slot.GetValue(target);
                fixture.RegisterDeclared(slot.MemberType, slot.Name, provided);
            }
            else if (sutAttr != null)
            {
                sutSlots.Add((slot, sutAttr));
            }
        }

        for (int index = 0; index < sutSlots.Count; index++)
        {
            var (slot, sutAttr) = sutSlots[index];
            MockBehavior behavior = sutAttr.UndeclaredBehavior ?? defaultUndeclaredBehavior;
            object sut = fixture.Create(slot.MemberType, behavior);
            slot.SetValue(target, sut);
            fixture.RegisterSut(slot.MemberType, sut);
        }

        return fixture;
    }

    private static void ValidateSingleRole(
        MemberSlot slot,
        bool isMock,
        bool isPartial,
        bool isProvide,
        bool isSut)
    {
        int roles = (isMock ? 1 : 0) + (isPartial ? 1 : 0) + (isProvide ? 1 : 0) + (isSut ? 1 : 0);

        if (roles > 1)
        {
            throw new MockException(
                $"Member '{slot.Name}' cannot combine multiple fixture attributes ([Mock], [PartialMock], [Provide], [Sut]).");
        }
    }

    private static List<MemberSlot> CollectMembers(Type type)
    {
        const BindingFlags flags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var hierarchy = new List<Type>();

        for (Type? current = type; current != null && current != typeof(object); current = current.BaseType)
            hierarchy.Add(current);

        var slots = new List<MemberSlot>();

        for (int level = hierarchy.Count - 1; level >= 0; level--)
        {
            Type current = hierarchy[level];

            foreach (FieldInfo field in current.GetFields(flags))
            {
                if (field.IsDefined(typeof(CompilerGeneratedAttribute), false))
                    continue;

                if (HasFixtureAttribute(field))
                    slots.Add(new(field, null));
            }

            foreach (PropertyInfo property in current.GetProperties(flags))
            {
                if (property.GetIndexParameters().Length != 0)
                    continue;

                if (HasFixtureAttribute(property))
                    slots.Add(new(null, property));
            }
        }

        return slots;
    }

    private static bool HasFixtureAttribute(MemberInfo member) =>
        member.IsDefined(typeof(MockAttribute), true)
        || member.IsDefined(typeof(PartialMockAttribute), true)
        || member.IsDefined(typeof(ProvideAttribute), true)
        || member.IsDefined(typeof(SutAttribute), true);

    private readonly struct MemberSlot(FieldInfo? fieldInfo, PropertyInfo? propertyInfo)
    {
        private readonly FieldInfo? fieldInfo = fieldInfo;
        private readonly PropertyInfo? propertyInfo = propertyInfo;

        internal string Name => fieldInfo != null ? fieldInfo.Name : propertyInfo!.Name;
        internal Type MemberType => fieldInfo != null ? fieldInfo.FieldType : propertyInfo!.PropertyType;

        internal T? GetCustomAttribute<T>() where T : Attribute =>
            fieldInfo != null ? fieldInfo.GetCustomAttribute<T>(true) : propertyInfo!.GetCustomAttribute<T>(true);

        internal object? GetValue(object target) =>
            fieldInfo != null ? fieldInfo.GetValue(target) : propertyInfo!.GetValue(target);

        internal void SetValue(object target, object? value)
        {
            if (fieldInfo != null)
            {
                fieldInfo.SetValue(target, value);
                return;
            }

            MethodInfo setter = propertyInfo!.GetSetMethod(true) ?? throw new MockException(
                $"Property '{propertyInfo.Name}' on '{target.GetType().Name}' must have a setter for fixture injection.");

            setter.Invoke(target, [value]);
        }
    }
}
