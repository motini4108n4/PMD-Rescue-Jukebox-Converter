import sys
from pathlib import Path

if '--cli' in sys.argv or 'cli' in Path(sys.executable).stem.lower():
    from cli import main
    args=[x for x in sys.argv[1:] if x!='--cli']
    sys.exit(main(args))
else:
    from app import main
    main()
